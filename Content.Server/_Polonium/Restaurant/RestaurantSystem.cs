using System.Linq;
using Content.Server._Polonium.Economy;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Stack;
using Content.Shared._Polonium.Restaurant;
using Content.Shared.Buckle;
using Content.Shared.Chat;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Database;
using Content.Shared.Dataset;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Random.Helpers;
using Content.Shared.Station.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Restaurant;

/// <summary>
/// Runs venues for robot tourists: opening from the terminal, guests, seats, orders and payment.
/// </summary>
public sealed partial class RestaurantSystem : SharedRestaurantSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EconomySummarySystem _economy = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private IngestionSystem _ingestion = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private OpenableSystem _openable = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TurfSystem _turf = default!;

    /// <summary>
    /// Guests walk, wait and fight on their own, so checking on them once a second is enough.
    /// </summary>
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How soon after opening or closing the terminal reacts to the button again.
    /// </summary>
    private static readonly TimeSpan ToggleDelay = TimeSpan.FromSeconds(1);

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RestaurantPortalComponent, PowerChangedEvent>(OnPortalPowerChanged);
        SubscribeLocalEvent<RestaurantPortalComponent, AnchorStateChangedEvent>(OnPortalAnchorChanged);
        SubscribeLocalEvent<RestaurantPortalComponent, ComponentShutdown>(OnPortalShutdown);
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);

        Subs.BuiEvents<RestaurantTerminalComponent>(RestaurantTerminalUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>((uid, comp, _) => UpdateTerminal((uid, comp)));
            subs.Event<RestaurantTerminalSetOpenMessage>(OnSetOpen);
            subs.Event<RestaurantTerminalArrangeSeatsMessage>(OnArrangeSeats);
        });

        InitializeCustomers();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;

        var portals = EntityQueryEnumerator<RestaurantPortalComponent>();
        while (portals.MoveNext(out var uid, out var comp))
        {
            if (comp.Open || comp.Guests.Count > 0)
                UpdatePortal((uid, comp));
        }

        var terminals = EntityQueryEnumerator<RestaurantTerminalComponent>();
        while (terminals.MoveNext(out var uid, out var comp))
        {
            if (_ui.IsUiOpen(uid, RestaurantTerminalUiKey.Key))
                UpdateTerminal((uid, comp));
        }
    }

    private void UpdatePortal(Entity<RestaurantPortalComponent> portal)
    {
        // A guest can vanish or be served while the others are checked.
        foreach (var guest in portal.Comp.Guests.ToArray())
        {
            if (!TerminatingOrDeleted(guest) && TryComp<RestaurantVisitComponent>(guest, out var visit))
                UpdateGuest(portal, (guest, visit));
        }

        if (!portal.Comp.Open || _timing.CurTime < portal.Comp.NextGuest)
            return;

        var venue = Proto.Index(portal.Comp.Venue);
        portal.Comp.NextGuest = _timing.CurTime + _random.Next(venue.MinGuestDelay, venue.MaxGuestDelay);

        // One guest may wait standing until a seat is free.
        if (portal.Comp.Guests.Count < venue.MaxGuests && portal.Comp.Guests.Count < portal.Comp.Seats.Count + 1)
            SpawnGuest(portal, venue);
    }

    #region Opening and closing

    /// <summary>
    /// Opens the venue if the portal has power, there is somewhere to sit and no other venue of the kind is open on the station.
    /// </summary>
    /// <param name="portal">Portal of the venue.</param>
    /// <param name="user">Whoever opens it.</param>
    /// <param name="error">Why it couldn't be opened.</param>
    public bool TryOpen(Entity<RestaurantPortalComponent> portal, EntityUid user, out LocId? error)
    {
        error = null;
        if (portal.Comp.Open)
            return true;

        if (!CanWork(portal))
        {
            error = "restaurant-terminal-portal-unpowered";
            return false;
        }

        if (OtherVenueOpen(portal))
        {
            error = "restaurant-terminal-other-open";
            return false;
        }

        ArrangeSeats(portal);
        if (portal.Comp.Seats.Count == 0)
        {
            error = "restaurant-terminal-no-seats";
            return false;
        }

        portal.Comp.Open = true;
        portal.Comp.OpenedBy = user;

        // Neither reopening nor switching between portals may bring guests faster than keeping one venue open.
        TakeOverQueue(portal);
        var firstGuest = _timing.CurTime + Proto.Index(portal.Comp.Venue).FirstGuestDelay;
        if (portal.Comp.NextGuest < firstGuest)
            portal.Comp.NextGuest = firstGuest;

        _appearance.SetData(portal, RestaurantPortalVisuals.Open, true);
        _adminLog.Add(LogType.Economy, LogImpact.Low, $"{ToPrettyString(user):player} opened the venue of {ToPrettyString(portal):entity}");
        return true;
    }

    /// <summary>
    /// Closes the venue. The guests walk back to the portal.
    /// </summary>
    public void Close(Entity<RestaurantPortalComponent> portal, EntityUid? user = null)
    {
        if (!portal.Comp.Open)
            return;

        portal.Comp.Open = false;
        _appearance.SetData(portal, RestaurantPortalVisuals.Open, false);

        foreach (var guest in portal.Comp.Guests.ToArray())
        {
            if (TryComp<RestaurantVisitComponent>(guest, out var visit) && visit.Status != RestaurantCustomerStatus.Leaving)
                Leave(portal, (guest, visit), served: false);
        }

        DeleteSeats(portal);

        if (user != null)
            _adminLog.Add(LogType.Economy, LogImpact.Low, $"{ToPrettyString(user.Value):player} closed the venue of {ToPrettyString(portal):entity}");
    }

    /// <summary>
    /// Closes the venue at once: without a working portal the guests have no way back, so they vanish.
    /// </summary>
    private void ShutDown(Entity<RestaurantPortalComponent> portal)
    {
        portal.Comp.Open = false;
        if (!TerminatingOrDeleted(portal))
            _appearance.SetData(portal, RestaurantPortalVisuals.Open, false);

        foreach (var guest in portal.Comp.Guests)
        {
            // They didn't leave because of the service.
            if (TryComp<RestaurantVisitComponent>(guest, out var visit))
                visit.Status = RestaurantCustomerStatus.Leaving;

            QueueDel(guest);
        }

        DeleteSeats(portal);
    }

    private bool CanWork(EntityUid portal)
    {
        return Transform(portal).Anchored
               && _power.IsPowered(portal)
               && _ticker.RunLevel != GameRunLevel.PostRound;
    }

    /// <summary>
    /// One venue of a kind per station, so more portals don't mean more guests.
    /// </summary>
    private bool OtherVenueOpen(Entity<RestaurantPortalComponent> portal)
    {
        var station = _station.GetOwningStation(portal);
        var query = EntityQueryEnumerator<RestaurantPortalComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (uid != portal.Owner
                && comp.Open
                && comp.Venue == portal.Comp.Venue
                && _station.GetOwningStation(uid) == station)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Continues where the station's other venues of the kind left off: when the next guest comes and which unique ones were there.
    /// </summary>
    private void TakeOverQueue(Entity<RestaurantPortalComponent> portal)
    {
        var station = _station.GetOwningStation(portal);
        var query = EntityQueryEnumerator<RestaurantPortalComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (uid == portal.Owner || comp.Venue != portal.Comp.Venue || _station.GetOwningStation(uid) != station)
                continue;

            if (comp.NextGuest > portal.Comp.NextGuest)
                portal.Comp.NextGuest = comp.NextGuest;

            portal.Comp.UniqueSeen.UnionWith(comp.UniqueSeen);
        }
    }

    private void OnPortalPowerChanged(Entity<RestaurantPortalComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            ShutDown(ent);
    }

    private void OnPortalAnchorChanged(Entity<RestaurantPortalComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored)
            ShutDown(ent);
    }

    private void OnPortalShutdown(Entity<RestaurantPortalComponent> ent, ref ComponentShutdown args)
    {
        ShutDown(ent);
    }

    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.PostRound)
            return;

        var query = EntityQueryEnumerator<RestaurantPortalComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            ShutDown((uid, comp));
        }
    }

    #endregion

    #region Terminal

    private void OnSetOpen(Entity<RestaurantTerminalComponent> ent, ref RestaurantTerminalSetOpenMessage args)
    {
        if (!CheckAccess(ent, args.Actor))
            return;

        if (FindPortal(ent) is not { } portal)
        {
            _popup.PopupEntity(Loc.GetString("restaurant-terminal-no-portal"), ent, args.Actor);
            return;
        }

        // Opening searches the whole room for seats, so a client can't ask for it many times a second.
        if (_timing.CurTime < portal.Comp.NextToggle)
            return;

        portal.Comp.NextToggle = _timing.CurTime + ToggleDelay;

        if (!args.Open)
            Close(portal, args.Actor);
        else if (!TryOpen(portal, args.Actor, out var error) && error != null)
            _popup.PopupEntity(Loc.GetString(error), ent, args.Actor);

        UpdateTerminal(ent);
    }

    private void OnArrangeSeats(Entity<RestaurantTerminalComponent> ent, ref RestaurantTerminalArrangeSeatsMessage args)
    {
        if (!CheckAccess(ent, args.Actor) || FindPortal(ent) is not { Comp.Open: true } portal)
            return;

        // Laying the seats out searches the whole room, so the button is limited like the automatic search.
        if (_timing.CurTime < portal.Comp.NextArrange)
        {
            _popup.PopupEntity(Loc.GetString("restaurant-terminal-arrange-wait"), ent, args.Actor);
            return;
        }

        ArrangeSeats(portal);
        _popup.PopupEntity(Loc.GetString("restaurant-terminal-arranged", ("count", portal.Comp.Seats.Count)), ent, args.Actor);
        UpdateTerminal(ent);
    }

    private bool CheckAccess(EntityUid terminal, EntityUid user)
    {
        if (AccessReader.IsAllowed(user, terminal))
            return true;

        _popup.PopupEntity(Loc.GetString("restaurant-terminal-no-access"), terminal, user);
        return false;
    }

    /// <summary>
    /// The nearest portal of the terminal's kind of venue.
    /// </summary>
    private Entity<RestaurantPortalComponent>? FindPortal(Entity<RestaurantTerminalComponent> terminal)
    {
        Entity<RestaurantPortalComponent>? nearest = null;
        var range = terminal.Comp.LinkRange;

        var query = EntityQueryEnumerator<RestaurantPortalComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Venue != terminal.Comp.Venue || GetGridDistance(terminal, uid) is not { } distance || distance > range)
                continue;

            nearest = (uid, comp);
            range = distance;
        }

        return nearest;
    }

    /// <summary>
    /// Distance between two entities on the same grid, null if they are on different ones.
    /// </summary>
    private float? GetGridDistance(EntityUid first, EntityUid second)
    {
        var a = Transform(first);
        var b = Transform(second);
        if (a.GridUid == null || a.GridUid != b.GridUid)
            return null;

        return a.Coordinates.TryDistance(EntityManager, _transform, b.Coordinates, out var distance) ? distance : null;
    }

    /// <summary>
    /// Has the venue's terminal read a new order out loud.
    /// </summary>
    private void AnnounceOrder(Entity<RestaurantPortalComponent> portal, EntityUid guest, string order)
    {
        var query = EntityQueryEnumerator<RestaurantTerminalComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!_power.IsPowered(uid) || FindPortal((uid, comp))?.Owner != portal.Owner)
                continue;

            Say(uid, Loc.GetString("restaurant-terminal-announce-order", ("guest", Name(guest)), ("order", order)));
            return;
        }
    }

    private void UpdateTerminal(Entity<RestaurantTerminalComponent> ent)
    {
        var guests = new List<RestaurantTerminalGuest>();
        if (FindPortal(ent) is not { } portal)
        {
            _ui.SetUiState(ent.Owner, RestaurantTerminalUiKey.Key, new RestaurantTerminalUiState(false, false, false, 0, 0, 0, 0, 0, guests));
            return;
        }

        foreach (var guest in portal.Comp.Guests)
        {
            if (!TryComp<RestaurantVisitComponent>(guest, out var visit) || !TryComp<RestaurantCustomerComponent>(guest, out var customer))
                continue;

            guests.Add(new RestaurantTerminalGuest(Name(guest), GetStatus(visit), customer.Order, customer.OrderItem, GetPatience(visit)));
        }

        var free = portal.Comp.Seats.Count(seat => TryComp<RestaurantSeatComponent>(seat, out var comp) && comp.Guest == null);
        _ui.SetUiState(ent.Owner, RestaurantTerminalUiKey.Key, new RestaurantTerminalUiState(
            true,
            CanWork(portal),
            portal.Comp.Open,
            portal.Comp.Served,
            portal.Comp.Lost,
            portal.Comp.Income,
            free,
            portal.Comp.Seats.Count,
            guests));
    }

    #endregion

    private void Say(EntityUid speaker, string message)
    {
        _chat.TrySendInGameICMessage(speaker,
            message,
            InGameICChatType.Speak,
            ChatTransmitRange.GhostRangeLimit,
            hideLog: true,
            checkRadioPrefix: false,
            ignoreActionBlocker: true);
    }

    private void Say(EntityUid speaker, ProtoId<LocalizedDatasetPrototype> lines)
    {
        Say(speaker, _random.Pick(Proto.Index(lines)));
    }
}
