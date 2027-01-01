using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.PdaApps;
using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Power;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.PdaApps;

/// <summary>
/// Handles the machine that PDAs download programs from: its cartridges and the access they need.
/// </summary>
public sealed partial class PdaAppServerSystem : SharedPdaAppServerSystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PdaAppServerComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<PdaAppServerComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<PdaAppServerComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<PdaAppServerComponent, ContainerIsInsertingAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<PdaAppServerComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<PdaAppServerComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<PdaAppServerComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<PdaAppServerComponent, DestructionEventArgs>(OnDestruction);

        Subs.BuiEvents<PdaAppServerComponent>(PdaAppServerUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>(OnUiOpened);
                subs.Event<PdaAppServerSetAccessMessage>(OnSetAccess);
                subs.Event<PdaAppServerResetAccessMessage>(OnResetAccess);
                subs.Event<PdaAppServerEjectMessage>(OnEject);
            });
    }

    private void OnInit(Entity<PdaAppServerComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, PdaAppServerComponent.ContainerId);
    }

    private void OnShutdown(Entity<PdaAppServerComponent> ent, ref ComponentShutdown args)
    {
        RaiseServersChanged();
    }

    private void OnPowerChanged(Entity<PdaAppServerComponent> ent, ref PowerChangedEvent args)
    {
        RaiseServersChanged();
    }

    private void OnInsertAttempt(Entity<PdaAppServerComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID == PdaAppServerComponent.ContainerId && !HasComp<PdaAppComponent>(args.EntityUid))
            args.Cancel();
    }

    private void OnInserted(Entity<PdaAppServerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == PdaAppServerComponent.ContainerId)
            OnAppsChanged(ent);
    }

    private void OnRemoved(Entity<PdaAppServerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != PdaAppServerComponent.ContainerId || TerminatingOrDeleted(ent))
            return;

        // Access is set in the server, so a cartridge taken out of it starts from the default again.
        if (TryComp<PdaAppComponent>(args.Entity, out var app))
            app.CustomAccess = null;

        OnAppsChanged(ent);
    }

    private void OnInteractUsing(Entity<PdaAppServerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !HasComp<PdaAppComponent>(args.Used)
            || Prototype(args.Used) is not { } proto
            || !_container.TryGetContainer(ent, PdaAppServerComponent.ContainerId, out var container))
            return;

        args.Handled = true;

        if (TryGetApp(ent, proto.ID, out _))
        {
            _popup.PopupEntity(Loc.GetString("pda-app-server-popup-duplicate"), ent, args.User);
            return;
        }

        if (!_hands.TryDropIntoContainer(args.User, args.Used, container))
            return;

        _audio.PlayPvs(ent.Comp.InsertSound, ent);
        _popup.PopupEntity(Loc.GetString("pda-app-server-popup-inserted", ("cartridge", args.Used)), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.User):player} inserted {ToPrettyString(args.Used):cartridge} into {ToPrettyString(ent):server}");
    }

    /// <summary>
    /// Damage high enough to destroy the server at once skips the threshold that empties it, so that's done here.
    /// </summary>
    private void OnDestruction(Entity<PdaAppServerComponent> ent, ref DestructionEventArgs args)
    {
        if (_container.TryGetContainer(ent, PdaAppServerComponent.ContainerId, out var container))
            _container.EmptyContainer(container, true);
    }

    private void OnUiOpened(Entity<PdaAppServerComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnSetAccess(Entity<PdaAppServerComponent> ent, ref PdaAppServerSetAccessMessage args)
    {
        // Collections from the network can be null.
        if (args.Levels is not { } levels || !TryGetManagedApp(ent, args.Cartridge, args.Actor, out var app))
            return;

        var allowed = GetAccessLevels(ent.Comp);
        var access = new HashSet<ProtoId<AccessLevelPrototype>>(app.Value.Comp.Access);
        foreach (var level in levels)
        {
            if (!allowed.Contains(level))
                continue;

            if (args.Enabled)
                access.Add(level);
            else
                access.Remove(level);
        }

        app.Value.Comp.CustomAccess = access.SetEquals(app.Value.Comp.DefaultAccess) ? null : access;
        OnAccessChanged(ent, app.Value, args.Actor);
    }

    private void OnResetAccess(Entity<PdaAppServerComponent> ent, ref PdaAppServerResetAccessMessage args)
    {
        if (!TryGetManagedApp(ent, args.Cartridge, args.Actor, out var app))
            return;

        app.Value.Comp.CustomAccess = null;
        OnAccessChanged(ent, app.Value, args.Actor);
    }

    private void OnEject(Entity<PdaAppServerComponent> ent, ref PdaAppServerEjectMessage args)
    {
        if (!TryGetManagedApp(ent, args.Cartridge, args.Actor, out var app)
            || !_container.TryGetContainer(ent, PdaAppServerComponent.ContainerId, out var container)
            || !_container.Remove(app.Value.Owner, container))
            return;

        _hands.PickupOrDrop(args.Actor, app.Value, dropNear: true);
        _audio.PlayPvs(ent.Comp.EjectSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):player} took {ToPrettyString(app.Value):cartridge} out of {ToPrettyString(ent):server}");
    }

    private void OnAccessChanged(Entity<PdaAppServerComponent> ent, Entity<PdaAppComponent> app, EntityUid user)
    {
        _adminLog.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(user):player} set download access of {ToPrettyString(app):cartridge} in {ToPrettyString(ent):server} to [{string.Join(", ", app.Comp.Access)}]");
        OnAppsChanged(ent);
    }

    private void OnAppsChanged(Entity<PdaAppServerComponent> ent)
    {
        UpdateUi(ent);
        RaiseServersChanged();
    }

    private void RaiseServersChanged()
    {
        var ev = new PdaAppServersChangedEvent();
        RaiseLocalEvent(ref ev);
    }

    /// <summary>
    /// Finds a cartridge in the server that the user is allowed to manage.
    /// </summary>
    private bool TryGetManagedApp(Entity<PdaAppServerComponent> ent, NetEntity netCartridge, EntityUid user, [NotNullWhen(true)] out Entity<PdaAppComponent>? app)
    {
        app = null;
        if (!_accessReader.IsAllowed(user, ent))
        {
            _popup.PopupEntity(Loc.GetString("pda-app-server-popup-no-access"), ent, user);
            return false;
        }

        if (!TryGetEntity(netCartridge, out var cartridge)
            || !_container.TryGetContainer(ent, PdaAppServerComponent.ContainerId, out var container)
            || !container.Contains(cartridge.Value)
            || !TryComp<PdaAppComponent>(cartridge, out var comp))
            return false;

        app = (cartridge.Value, comp);
        return true;
    }

    private HashSet<ProtoId<AccessLevelPrototype>> GetAccessLevels(PdaAppServerComponent server)
    {
        var levels = new HashSet<ProtoId<AccessLevelPrototype>>();
        foreach (var group in server.AccessGroups)
        {
            if (_proto.Resolve(group, out var proto))
                levels.UnionWith(proto.Tags);
        }

        return levels;
    }

    private void UpdateUi(Entity<PdaAppServerComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, PdaAppServerUiKey.Key))
            return;

        var apps = GetApps(ent)
            .Select(app => new PdaAppServerEntry(GetNetEntity(app.Owner), Prototype(app)!.ID, app.Comp.Access, app.Comp.CustomAccess != null))
            .ToList();
        _ui.SetUiState(ent.Owner, PdaAppServerUiKey.Key, new PdaAppServerUiState(apps));
    }

    /// <summary>
    /// Gets the server that PDAs at the same station as the given entity use. If there are more of them,
    /// the oldest powered one is used and the others wait as spares.
    /// </summary>
    public bool TryGetServer(EntityUid uid, [NotNullWhen(true)] out Entity<PdaAppServerComponent>? server)
    {
        server = null;
        if (_station.GetOwningStation(uid) is not { } station)
            return false;

        var query = EntityQueryEnumerator<PdaAppServerComponent>();
        while (query.MoveNext(out var serverUid, out var comp))
        {
            if (server is { } current && current.Owner.Id < serverUid.Id
                || TerminatingOrDeleted(serverUid)
                || !_power.IsPowered(serverUid)
                || _station.GetOwningStation(serverUid) != station)
                continue;

            server = (serverUid, comp);
        }

        return server != null;
    }

    /// <summary>
    /// Gets the cartridges in the server.
    /// </summary>
    public IEnumerable<Entity<PdaAppComponent>> GetApps(EntityUid server)
    {
        if (!_container.TryGetContainer(server, PdaAppServerComponent.ContainerId, out var container))
            yield break;

        foreach (var cartridge in container.ContainedEntities)
        {
            if (Prototype(cartridge) != null && TryComp<PdaAppComponent>(cartridge, out var app))
                yield return (cartridge, app);
        }
    }

    /// <summary>
    /// Finds the server's cartridge of the given prototype.
    /// </summary>
    public bool TryGetApp(EntityUid server, EntProtoId proto, [NotNullWhen(true)] out Entity<PdaAppComponent>? app)
    {
        foreach (var candidate in GetApps(server))
        {
            if (Prototype(candidate)?.ID != proto.Id)
                continue;

            app = candidate;
            return true;
        }

        app = null;
        return false;
    }

    /// <summary>
    /// Whether the ID card allows downloading the program.
    /// </summary>
    public bool CanDownload(EntityUid? idCard, PdaAppComponent app)
    {
        if (app.Access.Count == 0)
            return true;

        return idCard is { } card && _accessReader.FindAccessTags(card).Any(app.Access.Contains);
    }
}

/// <summary>
/// Raised when the programs offered by app servers may have changed: their cartridges, access or power.
/// </summary>
[ByRefEvent]
public record struct PdaAppServersChangedEvent;
