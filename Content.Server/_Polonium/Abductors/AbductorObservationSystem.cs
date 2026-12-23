using Content.Shared._Polonium.Abductors;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Follower;
using Content.Shared.Follower.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Abductors;

public sealed partial class AbductorObservationSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.5);

    [Dependency] private AbductorGlandSystem _glands = default!;
    [Dependency] private AbductorShipSystem _ship = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private FollowerSystem _follower = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationAiVisionSystem _vision = default!;
    [Dependency] private TurfSystem _turf = default!;

    private readonly HashSet<Entity<MobStateComponent>> _nearby = new();
    private readonly List<EntityUid> _ghosts = new();
    private readonly List<(EntityUid Ghost, EntityUid Observer)> _latecomers = new();
    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AbductorObservationConsoleComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<AbductorObservationConsoleComponent, AbductorSendPadActionEvent>(OnSendPad);
        SubscribeLocalEvent<AbductorObservationConsoleComponent, AbductorSendSelfActionEvent>(OnSendSelf);
        SubscribeLocalEvent<AbductorObservationConsoleComponent, AbductorRetrieveActionEvent>(OnRetrieve);
        SubscribeLocalEvent<AbductorObservationConsoleComponent, AbductorSetReleaseActionEvent>(OnSetRelease);
        SubscribeLocalEvent<AbductorObservationConsoleComponent, AbductorPulseGlandActionEvent>(OnPulse);
        SubscribeLocalEvent<AbductorObservationConsoleComponent, AbductorExitObservationActionEvent>(OnExit);
        SubscribeLocalEvent<AbductorObserverComponent, ComponentShutdown>(OnObserverShutdown);
        SubscribeLocalEvent<AbductorObserverComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<AbductorObserverComponent, EntityStartedFollowingEvent>(OnFollowed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var (ghost, watched) in _latecomers)
        {
            if (TryComp<AbductorObserverComponent>(watched, out var watching)
                && Exists(watching.Eye)
                && CompOrNull<FollowerComponent>(ghost)?.Following == watched)
            {
                _follower.StartFollowingEntity(ghost, watching.Eye);
            }
        }

        _latecomers.Clear();

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + CheckInterval;

        var query = EntityQueryEnumerator<AbductorObserverComponent>();
        while (query.MoveNext(out var uid, out var observer))
        {
            if (TerminatingOrDeleted(observer.Console)
                || _ship.IsInFlight(Transform(observer.Console).GridUid)
                || !_blocker.CanInteract(uid, observer.Console)
                || !_interaction.InRangeUnobstructed(uid, observer.Console))
            {
                RemCompDeferred<AbductorObserverComponent>(uid);
            }
        }
    }

    private void OnActivate(Entity<AbductorObservationConsoleComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        var user = args.User;
        if (!_ship.TryGetShip(user, out var ship))
        {
            _popup.PopupEntity(Loc.GetString("abductor-unfamiliar"), ent, user);
            return;
        }

        if (HasComp<AbductorObserverComponent>(user))
            return;

        if (_ship.IsInFlight(ship))
        {
            _popup.PopupEntity(Loc.GetString("abductor-drive-in-flight"), ent, user);
            return;
        }

        var reading = ent.Comp.User is { } current && Exists(current);
        var start = reading && TryComp<AbductorObserverComponent>(ent.Comp.User, out var operating) && Exists(operating.Eye)
            ? Transform(operating.Eye).Coordinates
            : GetStartView(ship);

        if (start is not { } view)
        {
            _popup.PopupEntity(Loc.GetString("abductor-observation-no-signal"), ent, user);
            return;
        }

        var eye = SpawnAtPosition(reading ? ent.Comp.ReaderEyePrototype : ent.Comp.EyePrototype, view);
        _metaData.SetEntityName(eye, Name(user));
        var observer = EnsureComp<AbductorObserverComponent>(user);
        observer.Eye = eye;
        observer.Console = ent;
        observer.StationGrid = ship.Comp.StationGrid;
        observer.ReleasePoint = ship.Comp.ReleasePoint;
        Dirty(user, observer);

        _eye.SetDrawFov(user, false);
        _eye.SetTarget(user, eye);
        _mover.SetRelay(user, eye);
        MoveGhosts(user, eye);

        if (reading)
        {
            GrantReaderActions(ent, user);
            _ship.Notify(user, Loc.GetString("abductor-observation-read-only"));
            return;
        }

        ent.Comp.User = user;
        GrantActions(ent, user);
    }

    /// <summary>
    /// Ghosts watch what the abductor watches, so they follow the eye for as long as the console is in use.
    /// </summary>
    private void MoveGhosts(EntityUid from, EntityUid to)
    {
        if (!TryComp<FollowedComponent>(from, out var followed))
            return;

        _ghosts.Clear();
        foreach (var follower in followed.Following)
        {
            if (HasComp<GhostComponent>(follower))
                _ghosts.Add(follower);
        }

        foreach (var ghost in _ghosts)
        {
            _follower.StartFollowingEntity(ghost, to);
        }
    }

    private void OnFollowed(Entity<AbductorObserverComponent> ent, ref EntityStartedFollowingEvent args)
    {
        // The follower system is still in the middle of attaching the ghost here.
        if (HasComp<GhostComponent>(args.Follower))
            _latecomers.Add((args.Follower, ent));
    }

    private void GrantActions(Entity<AbductorObservationConsoleComponent> ent, EntityUid user)
    {
        if (ent.Comp.ActionEntities.Count == 0)
        {
            foreach (var proto in ent.Comp.Actions)
            {
                EntityUid? action = null;
                if (_actions.AddAction(user, ref action, proto, ent))
                    ent.Comp.ActionEntities.Add(action.Value);
            }

            return;
        }

        for (var i = 0; i < ent.Comp.ActionEntities.Count; i++)
        {
            EntityUid? action = ent.Comp.ActionEntities[i];
            _actions.AddAction(user, ref action, ent.Comp.Actions[i], ent);
        }
    }

    private void GrantReaderActions(Entity<AbductorObservationConsoleComponent> ent, EntityUid user)
    {
        var granted = new List<EntityUid>();
        foreach (var proto in ent.Comp.ReaderActions)
        {
            EntityUid? action = null;
            if (_actions.AddAction(user, ref action, proto, ent))
                granted.Add(action.Value);
        }

        ent.Comp.ReaderActionEntities[user] = granted;
    }

    private EntityCoordinates? GetStartView(Entity<AbductorShipComponent> ship)
    {
        if (ship.Comp.LastView is { } last && _ship.IsOnStationMap(ship, last))
            return last;

        return ship.Comp.StationGrid is { } grid && TryComp<MapGridComponent>(grid, out var gridComp)
            ? new EntityCoordinates(grid, gridComp.LocalAABB.Center)
            : null;
    }

    private void OnObserverShutdown(Entity<AbductorObserverComponent> ent, ref ComponentShutdown args)
    {
        var reader = false;
        if (TryComp<AbductorObservationConsoleComponent>(ent.Comp.Console, out var console))
        {
            if (console.ReaderActionEntities.Remove(ent.Owner, out var granted))
            {
                reader = true;
                foreach (var action in granted)
                {
                    _actions.RemoveAction(ent.Owner, action);
                    QueueDel(action);
                }
            }
            else if (console.User == ent.Owner)
            {
                console.User = null;
                foreach (var action in console.ActionEntities)
                {
                    if (Exists(action))
                        _actions.RemoveAction(ent.Owner, action);
                }
            }
        }

        if (!reader && _ship.TryGetShip(ent, out var ship) && Exists(ent.Comp.Eye))
            _ship.SetLastView(ship, Transform(ent.Comp.Eye).Coordinates);

        if (!TerminatingOrDeleted(ent))
        {
            _eye.SetTarget(ent, null);
            _eye.SetDrawFov(ent, true);
            MoveGhosts(ent.Comp.Eye, ent);
        }

        QueueDel(ent.Comp.Eye);
    }

    private void OnPlayerDetached(Entity<AbductorObserverComponent> ent, ref PlayerDetachedEvent args)
    {
        RemCompDeferred<AbductorObserverComponent>(ent);
    }

    private void OnSendPad(Entity<AbductorObservationConsoleComponent> ent, ref AbductorSendPadActionEvent args)
    {
        if (args.Handled || ent.Comp.User != args.Performer || !TryGetLanding(args.Performer, out var ship, out var landing))
            return;

        if (!_ship.TryGetTelepad(ship, out var telepad))
        {
            _ship.Notify(args.Performer, Loc.GetString("abductor-no-telepad"));
            return;
        }

        args.Handled = true;
        _ship.BeginWarp(landing, landing, ent.Comp.DropDelay, telepad: telepad);
    }

    private void OnSendSelf(Entity<AbductorObservationConsoleComponent> ent, ref AbductorSendSelfActionEvent args)
    {
        if (args.Handled || ent.Comp.User != args.Performer || !TryGetLanding(args.Performer, out _, out var landing))
            return;

        args.Handled = true;
        _ship.BeginWarp(landing, landing, ent.Comp.DropDelay, args.Performer);
    }

    private void OnRetrieve(Entity<AbductorObservationConsoleComponent> ent, ref AbductorRetrieveActionEvent args)
    {
        if (!args.Handled && ent.Comp.User == args.Performer && _ship.TryGetShip(args.Performer, out var ship))
            args.Handled = _ship.TryRetrieve(ship, args.Performer, ent.Comp.RetrieveDelay);
    }

    private void OnSetRelease(Entity<AbductorObservationConsoleComponent> ent, ref AbductorSetReleaseActionEvent args)
    {
        if (args.Handled || ent.Comp.User != args.Performer || !TryGetLanding(args.Performer, out var ship, out var landing))
            return;

        args.Handled = true;
        _ship.SetReleasePoint(ship, landing);

        var query = EntityQueryEnumerator<AbductorObserverComponent>();
        while (query.MoveNext(out var uid, out var observer))
        {
            if (observer.Console != ent.Owner)
                continue;

            observer.ReleasePoint = landing;
            Dirty(uid, observer);
        }

        _ship.Notify(args.Performer, Loc.GetString("abductor-release-set"));
    }

    private void OnPulse(Entity<AbductorObservationConsoleComponent> ent, ref AbductorPulseGlandActionEvent args)
    {
        var user = args.Performer;
        if (args.Handled
            || ent.Comp.User != user
            || !_ship.TryGetShip(user, out var ship)
            || !TryComp<AbductorObserverComponent>(user, out var observer))
        {
            return;
        }

        var view = Transform(observer.Eye).Coordinates;
        if (!IsOnCamera(ship, view) || FindGlandCarrier(view, ent.Comp.PulseRange) is not { } specimen)
        {
            _ship.Notify(user, Loc.GetString("abductor-pulse-no-specimen"));
            return;
        }

        var where = Transform(specimen).Coordinates;
        var result = _glands.Pulse(specimen);
        if (result == AbductorPulseResult.Recharging)
        {
            _ship.Notify(user, Loc.GetString("abductor-pulse-recharging"));
            return;
        }

        if (result == AbductorPulseResult.NoGland)
            return;

        args.Handled = true;
        SpawnAtPosition(ent.Comp.PulseEffect, Transform(specimen).Coordinates);
        _popup.PopupEntity(Loc.GetString("abductor-pulse-felt"), specimen, specimen, PopupType.MediumCaution);
        _popup.PopupEntity(
            Loc.GetString("abductor-pulse-seen"),
            specimen,
            Filter.PvsExcept(specimen),
            true,
            PopupType.MediumCaution);

        if (result == AbductorPulseResult.Passive)
            _ship.Notify(user, Loc.GetString("abductor-pulse-passive"));

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} pulsed the abductor gland of {ToPrettyString(specimen):target} from an observation console");
        var ev = new AbductorGlandPulsedEvent(ship, specimen, user, where);
        RaiseLocalEvent(ship, ref ev, true);
    }

    private EntityUid? FindGlandCarrier(EntityCoordinates view, float range)
    {
        _nearby.Clear();
        _lookup.GetEntitiesInRange(view, range, _nearby, LookupFlags.Uncontained);

        var center = _transform.ToMapCoordinates(view).Position;
        EntityUid? closest = null;
        var closestDistance = float.MaxValue;
        foreach (var mob in _nearby)
        {
            if (_mobState.IsDead(mob, mob.Comp) || !_glands.HasAwakeGland(mob))
                continue;

            var distance = (_transform.GetWorldPosition(mob) - center).LengthSquared();
            if (distance >= closestDistance)
                continue;

            closest = mob;
            closestDistance = distance;
        }

        return closest;
    }

    private void OnExit(Entity<AbductorObservationConsoleComponent> ent, ref AbductorExitObservationActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        RemCompDeferred<AbductorObserverComponent>(args.Performer);
    }

    /// <summary>
    /// The tile under the observer's eye, if it is a free station floor that a camera can see.
    /// </summary>
    private bool TryGetLanding(EntityUid user, out Entity<AbductorShipComponent> ship, out EntityCoordinates landing)
    {
        landing = default;
        if (!_ship.TryGetShip(user, out ship) || !TryComp<AbductorObserverComponent>(user, out var observer))
            return false;

        var coords = Transform(observer.Eye).Coordinates;
        if (!IsOnCamera(ship, coords)
            || !_turf.TryGetTileRef(coords, out var tile)
            || !_ship.IsFreeFloor(coords))
        {
            _ship.Notify(user, Loc.GetString("abductor-landing-blocked"));
            return false;
        }

        landing = _turf.GetTileCenter(tile.Value);
        return true;
    }

    private bool IsOnCamera(Entity<AbductorShipComponent> ship, EntityCoordinates coords)
    {
        return _transform.GetGrid(coords) is { } gridUid
            && gridUid != ship.Owner
            && TryComp<MapGridComponent>(gridUid, out var grid)
            && TryComp<BroadphaseComponent>(gridUid, out var broadphase)
            && _vision.IsAccessible((gridUid, broadphase, grid), _map.CoordinatesToTile(gridUid, grid, coords));
    }
}
