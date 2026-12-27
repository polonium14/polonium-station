// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._Polonium.BloodCult.Components;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Popups;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.ActionBlocker;
using Content.Shared.Bible.Components;
using Content.Shared.Chat;
using Content.Shared.Construction.EntitySystems;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Physics;
using Content.Shared.Pinpointer;
using Content.Shared.Popups;
using Content.Shared.Timing.Systems;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Drawing, scraping off and invoking blood runes. What each rune does is in the other parts of this class.
/// </summary>
public sealed partial class BloodCultRuneSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private AnchorableSystem _anchorable = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BloodCultRuleSystem _rule = default!;
    [Dependency] private BloodCultStructureSystem _structures = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedBloodCultSystem _cult = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    private static readonly EntProtoId TeleportInEffect = "CultTeleportInEffect";
    private static readonly EntProtoId TeleportOutEffect = "CultTeleportOutEffect";

    private readonly HashSet<Entity<CultBloodComponent>> _blood = new();
    private readonly HashSet<Entity<BloodCultMemberComponent>> _members = new();

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<RuneDrawerComponent>(BloodCultUiKey.Pick, subs =>
        {
            subs.Event<BloodCultPickMessage>(OnRunePicked);
        });
        Subs.BuiEvents<CultRuneTeleportComponent>(BloodCultUiKey.Name, subs =>
        {
            subs.Event<BloodCultNameMessage>(OnTeleportNamed);
        });
        Subs.BuiEvents<CultRuneTeleportComponent>(BloodCultUiKey.Destination, subs =>
        {
            subs.Event<BloodCultDestinationMessage>(OnTeleportPicked);
        });
        Subs.BuiEvents<CultRuneSummonComponent>(BloodCultUiKey.Destination, subs =>
        {
            subs.Event<BloodCultDestinationMessage>(OnSummonPicked);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateRending();
    }

    #region Drawing

    [SubscribeLocalEvent(after: [typeof(SharedBloodCultSystem)])]
    private void OnDaggerUse(Entity<RuneDrawerComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !_rule.TryGetRule(args.User, out var rule))
            return;

        args.Handled = true;
        var entries = new List<BloodCultPickEntry>();
        foreach (var rune in ProtoMan.EnumeratePrototypes<BloodRunePrototype>().OrderBy(rune => rune.Order))
        {
            var note = rune.RequiredPower > rule.Comp.Power
                ? Loc.GetString("blood-cult-rune-power-note", ("power", rune.RequiredPower))
                : null;
            entries.Add(new BloodCultPickEntry(rune.ID, rune.Rune, note));
        }

        _ui.SetUiState(ent.Owner, BloodCultUiKey.Pick, new BloodCultPickState(entries));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Pick, args.User);
    }

    private void OnRunePicked(Entity<RuneDrawerComponent> ent, ref BloodCultPickMessage args)
    {
        if (!ProtoMan.TryIndex<BloodRunePrototype>(args.Id, out var rune))
            return;

        _ui.CloseUi(ent.Owner, BloodCultUiKey.Pick, args.Actor);
        TryStartDrawing(ent, args.Actor, rune);
    }

    /// <summary>
    /// Starts drawing a rune under the cultist.
    /// </summary>
    public bool TryStartDrawing(Entity<RuneDrawerComponent> dagger, EntityUid user, BloodRunePrototype rune)
    {
        if (!_rule.TryGetRule(user, out var rule))
            return false;

        if (GetDrawProblem(user, rule, rune) is { } problem)
        {
            _popup.PopupEntity(problem, user, user, PopupType.MediumCaution);
            return false;
        }

        var coords = Transform(user).Coordinates.SnapToGrid(EntityManager);
        var ring = Spawn(rune.Unfinished, coords);
        var args = new DoAfterArgs(EntityManager, user, rune.DrawTime, new BloodCultDrawDoAfterEvent(rune.ID, GetNetEntity(ring)), dagger, used: dagger)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        // The cut is a part of drawing, so it can't interrupt it
        if (rune.DrawDamage is { } damage)
            _damageable.TryChangeDamage(user, damage, true, false);

        if (!_doAfter.TryStartDoAfter(args))
        {
            Del(ring);
            return false;
        }

        MarkBlood(ring, rune, rule);
        _audio.PlayPvs(dagger.Comp.StartSound, user);
        _popup.PopupEntity(Loc.GetString("blood-cult-rune-draw-start"), user, user);
        if (!rune.Announce)
            return true;

        _chat.DispatchGlobalAnnouncement(Loc.GetString("blood-cult-rune-draw-announcement", ("name", Name(user)), ("location", GetLocation(user))),
            Loc.GetString("blood-cult-announcement-sender"), colorOverride: Color.Red);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):player} started drawing {rune.ID} at {GetLocation(user)}");
        return true;
    }

    [SubscribeLocalEvent]
    private void OnDrawn(Entity<RuneDrawerComponent> ent, ref BloodCultDrawDoAfterEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var hasRing = TryGetEntity(args.Ring, out var ring);
        if (args.Cancelled || !hasRing || !ProtoMan.Resolve(args.Rune, out var rune) || !_rule.TryGetRule(args.User, out var rule))
        {
            if (hasRing)
                QueueDel(ring);

            return;
        }

        var coords = Transform(ring!.Value).Coordinates;
        Del(ring);
        SpawnRune(args.User, coords, rune, rule);
        _audio.PlayPvs(ent.Comp.EndSound, coords);
    }

    /// <summary>
    /// Creates a finished rune.
    /// </summary>
    public EntityUid SpawnRune(EntityUid user, EntityCoordinates coords, BloodRunePrototype rune, Entity<BloodCultRuleComponent> rule)
    {
        var uid = Spawn(rune.Rune, coords);
        MarkBlood(uid, rune, rule);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} drew {ToPrettyString(uid):rune} at {coords}");

        if (_navMap.TryGetNearestBeacon((uid, Transform(uid)), out var beacon, out _))
            _rule.AddDeed(user, CultDeed.RuneDrawn, beacon.Value.Owner.ToString());

        if (HasComp<CultRuneTeleportComponent>(uid))
            _ui.OpenUi(uid, BloodCultUiKey.Name, user);

        return uid;
    }

    /// <summary>
    /// Explains why a rune can't be drawn, or returns null if it can.
    /// </summary>
    public string? GetDrawProblem(EntityUid user, Entity<BloodCultRuleComponent> rule, BloodRunePrototype rune)
    {
        if (rule.Comp.Power < rune.RequiredPower)
            return Loc.GetString("blood-cult-rune-draw-power", ("power", rule.Comp.Power));

        var xform = Transform(user);
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid) || _station.GetOwningStation(gridUid) == null)
            return Loc.GetString("blood-cult-rune-draw-station");

        if (rune.Limit > 0 && CountRunes(rule, rune) >= rune.Limit)
            return Loc.GetString("blood-cult-rune-draw-limit");

        var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var reach = rune.Size / 2;
        for (var x = -reach; x <= reach; x++)
        {
            for (var y = -reach; y <= reach; y++)
            {
                var tile = center + new Vector2i(x, y);
                if (_map.GetTileRef(gridUid, grid, tile).Tile.IsEmpty || !_anchorable.TileFree((gridUid, grid), tile, (int) CollisionGroup.WallLayer))
                    return Loc.GetString("blood-cult-rune-draw-blocked");
            }
        }

        // Runes are bigger than the tile they are on, so the area of both has to be checked
        _blood.Clear();
        var coords = _map.GridTileToLocal(gridUid, grid, center);
        _lookup.GetEntitiesInRange(coords, reach + 1.5f, _blood, LookupFlags.All);
        foreach (var other in _blood)
        {
            var otherReach = other.Comp.Rune is { } id ? ProtoMan.Index(id).Size / 2 : 0;
            var distance = _map.TileIndicesFor(gridUid, grid, Transform(other).Coordinates) - center;
            if (Math.Max(Math.Abs(distance.X), Math.Abs(distance.Y)) <= reach + otherReach)
                return Loc.GetString("blood-cult-rune-draw-occupied");
        }

        return null;
    }

    private int CountRunes(EntityUid rule, BloodRunePrototype rune)
    {
        var count = 0;
        var query = EntityQueryEnumerator<CultBloodComponent>();
        while (query.MoveNext(out _, out var blood))
        {
            if (blood.Rule == rule && blood.Rune == rune.ID)
                count++;
        }

        return count;
    }

    private void MarkBlood(EntityUid uid, BloodRunePrototype rune, EntityUid rule)
    {
        var blood = EnsureComp<CultBloodComponent>(uid);
        blood.Rune = rune.ID;
        blood.Rule = rule;
    }

    private string GetLocation(EntityUid uid)
    {
        return _navMap.GetNearestBeaconString(uid, true);
    }

    #endregion

    #region Erasing

    [SubscribeLocalEvent]
    private void OnBloodInteract(Entity<CultBloodComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (HasComp<BibleComponent>(args.Used) && HasComp<BibleUserComponent>(args.User))
        {
            args.Handled = true;
            Erase(ent, args.User, "blood-cult-rune-blessed");
            return;
        }

        if (!TryComp<RuneDrawerComponent>(args.Used, out var dagger) || !_cult.IsMember(args.User))
            return;

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, dagger.EraseTime + ent.Comp.ExtraEraseTime, new BloodCultEraseDoAfterEvent(), ent, ent, args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        if (args.Handled)
            _popup.PopupEntity(Loc.GetString("blood-cult-rune-erase-start"), ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnBloodErased(Entity<CultBloodComponent> ent, ref BloodCultEraseDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        Erase(ent, args.User, "blood-cult-rune-erased");
    }

    private void Erase(Entity<CultBloodComponent> ent, EntityUid user, LocId message)
    {
        _popup.PopupCoordinates(Loc.GetString(message), Transform(ent).Coordinates, user);
        _adminLog.Add(LogType.Action, HasComp<CultRuneRendingComponent>(ent) ? LogImpact.High : LogImpact.Low, $"{ToPrettyString(user):player} erased {ToPrettyString(ent):rune}");
        QueueDel(ent);
    }

    #endregion

    #region Invoking

    [SubscribeLocalEvent]
    private void OnRuneActivate(Entity<CultRuneComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !_cult.IsMember(args.User))
            return;

        args.Handled = true;
        if (TryInvoke(ent, args.User) is { } problem)
            _popup.PopupEntity(problem, ent, args.User, PopupType.MediumCaution);
    }

    /// <summary>
    /// Invokes a rune with everyone who stands around it. Returns the reason when it doesn't work.
    /// </summary>
    public string? TryInvoke(Entity<CultRuneComponent> ent, EntityUid user)
    {
        var invokers = GetInvokers(ent, user);
        if (!invokers.Contains(user))
            return Loc.GetString("blood-cult-rune-invoke-closer");

        if (invokers.Count < ent.Comp.RequiredInvokers)
            return Loc.GetString("blood-cult-rune-invoke-more", ("count", ent.Comp.RequiredInvokers - invokers.Count));

        if (!_useDelay.TryResetDelay(ent.Owner, true))
            return Loc.GetString("blood-cult-rune-invoke-delay");

        var ev = new CultRuneInvokedEvent(user, invokers);
        RaiseLocalEvent(ent, ref ev);
        if (ev.Problem != null)
            return ev.Problem;

        foreach (var invoker in invokers)
        {
            if (ent.Comp.InvokeDamage is { } damage)
                _damageable.TryChangeDamage(invoker, damage, true, false);

            if ((ev.Incantation ?? ent.Comp.Incantation) is { } words)
                _chat.TrySendInGameICMessage(invoker, Loc.GetString(words), ent.Comp.ChatType, false, checkRadioPrefix: false);
        }

        return null;
    }

    /// <summary>
    /// Finds everyone who can help to invoke the rune.
    /// </summary>
    /// <param name="ent">The rune.</param>
    /// <param name="member">Somebody from the cult that uses the rune.</param>
    public List<EntityUid> GetInvokers(Entity<CultRuneComponent> ent, EntityUid member)
    {
        var invokers = new List<EntityUid>();
        if (!_rule.TryGetRule(member, out var rule))
            return invokers;

        _members.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.InvokeRange, _members);
        foreach (var other in _members)
        {
            if (other.Comp.Rule == rule.Owner && !HasComp<SoulShardComponent>(other) && _mobState.IsAlive(other) && _blocker.CanSpeak(other))
                invokers.Add(other);
        }

        return invokers;
    }

    #endregion

    /// <summary>
    /// Moves an entity with the effects and sounds of the cult.
    /// </summary>
    public void Teleport(EntityUid uid, EntityCoordinates target)
    {
        if (TryComp<PullableComponent>(uid, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(uid, pullable);

        if (TryComp<PullerComponent>(uid, out var puller) && puller.Pulling is { } pulled && TryComp<PullableComponent>(pulled, out var pulledComp))
            _pulling.TryStopPull(pulled, pulledComp);

        Spawn(TeleportOutEffect, Transform(uid).Coordinates);
        _transform.SetCoordinates(uid, target);
        _transform.AttachToGridOrMap(uid);
        Spawn(TeleportInEffect, target);
    }
}

/// <summary>
/// Raised on a rune when enough cultists invoke it.
/// </summary>
/// <param name="User">The cultist who touched the rune.</param>
/// <param name="Invokers">Everyone who takes part, the user included.</param>
/// <param name="Problem">Set when the rune can't work, with the reason.</param>
/// <param name="Incantation">Words to say instead of the usual ones.</param>
[ByRefEvent]
public record struct CultRuneInvokedEvent(EntityUid User, List<EntityUid> Invokers, string? Problem = null, LocId? Incantation = null);
