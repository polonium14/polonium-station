using Content.Server.Administration.Logs;
using Content.Shared.Antag;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Atmos;
using Content.Shared.Body.Components;
using Content.Shared.Buckle;
using Content.Shared.Database;
using Content.Shared.Ghost.Components;
using Content.Shared.Humanoid;
using Content.Shared.Maps;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Physics;
using Content.Shared.Spawners.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Watches the outsiders the infiltrators took with them and makes sure all of them get back to the station.
/// </summary>
public sealed partial class InfiltratorCaptiveSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private InfiltratorObjectiveSystem _objectives = default!;
    [Dependency] private InfiltratorRuleSystem _rule = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly EntProtoId SparksEffect = "EffectSparks";
    private static readonly SoundSpecifier ArrivalSound = new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg");

    private readonly HashSet<EntityUid> _present = new();
    private readonly List<EntityUid> _gone = new();
    private readonly List<EntityCoordinates> _points = new();

    /// <summary>
    /// Counts the time of every captive and sends back the ones whose time is up.
    /// </summary>
    public void Check(Entity<InfiltratorRuleComponent> rule)
    {
        FindPresent(rule);

        // The ones who are there at the moment the team dies or finishes have nobody to bring them back.
        var abandoned = IsAbandoned(rule);
        var abandonedNow = abandoned && !rule.Comp.Abandoned;
        rule.Comp.Abandoned = abandoned;

        _gone.Clear();
        foreach (var uid in rule.Comp.Captives.Keys)
        {
            if (!_present.Contains(uid))
                _gone.Add(uid);
        }

        foreach (var uid in _gone)
        {
            rule.Comp.Captives.Remove(uid);
        }

        var hasTarget = _objectives.TryGetKidnapping(rule, out var objective, out var target);
        if (hasTarget && !_present.Contains(target!.Value))
            _objectives.SetKidnapProgress(objective, 0f);

        foreach (var uid in _present)
        {
            if (!rule.Comp.Captives.TryGetValue(uid, out var captive))
                rule.Comp.Captives[uid] = captive = new InfiltratorCaptive();

            captive.Held += rule.Comp.CheckInterval;
            captive.HeldAlive = IsAlive(uid) ? captive.HeldAlive + rule.Comp.CheckInterval : TimeSpan.Zero;

            // Somebody may join or get back up after the last agent fell.
            if (!abandoned)
                captive.HeldAbandoned = null;
            else if (abandonedNow)
                captive.HeldAbandoned = TimeSpan.Zero;
            else if (captive.HeldAbandoned != null)
                captive.HeldAbandoned += rule.Comp.CheckInterval;

            var stranded = IsStranded(rule, uid);
            if (hasTarget && uid == target && !rule.Comp.Abandoned)
            {
                _objectives.SetKidnapProgress(objective, (float) (captive.HeldAlive / rule.Comp.CaptiveTime));
                if (captive.HeldAlive >= rule.Comp.CaptiveTime)
                {
                    _objectives.Complete(objective);
                    captive.Questioned = true;
                    TryReturn(rule, uid);
                    continue;
                }

                // A body cannot be interrogated, but the team gets the time to bring it back to life.
                if (stranded && captive.HeldAlive == TimeSpan.Zero && captive.Held >= rule.Comp.CaptiveTime)
                    TryReturn(rule, uid);

                continue;
            }

            if (captive.Questioned
                || stranded && (captive.HeldAbandoned >= rule.Comp.AbandonedCaptiveTime || captive.Held >= rule.Comp.CaptiveTime))
            {
                TryReturn(rule, uid);
            }
        }
    }

    /// <summary>
    /// Sends back everybody who has no way home. Nobody watches the captives after this.
    /// </summary>
    public void ReturnAll(Entity<InfiltratorRuleComponent> rule)
    {
        FindPresent(rule);
        foreach (var uid in _present)
        {
            if (IsStranded(rule, uid))
                TryReturn(rule, uid);
        }
    }

    /// <summary>
    /// Nobody can walk away from the base or from a cruiser in space.
    /// </summary>
    private bool IsStranded(Entity<InfiltratorRuleComponent> rule, EntityUid uid)
    {
        return Transform(uid).MapUid == rule.Comp.BaseMap || !IsDocked(rule.Comp.Shuttle);
    }

    private bool IsAbandoned(Entity<InfiltratorRuleComponent> rule)
    {
        if (rule.Comp.Finished)
            return true;

        foreach (var _ in _rule.GetLivingAgents(rule))
        {
            return false;
        }

        return true;
    }

    private void FindPresent(Entity<InfiltratorRuleComponent> rule)
    {
        _present.Clear();

        var mobs = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (mobs.MoveNext(out var uid, out _, out var xform))
        {
            if (IsInHands(rule, xform) && IsOutsider(uid) && (HasComp<HumanoidProfileComponent>(uid) || HasMind(uid)))
                _present.Add(uid);
        }

        // Somebody may be left with nothing but a brain, it has to get back too.
        var brains = EntityQueryEnumerator<BrainComponent, TransformComponent>();
        while (brains.MoveNext(out var uid, out _, out var xform))
        {
            if (IsInHands(rule, xform) && IsOutsider(uid) && HasMind(uid))
                _present.Add(uid);
        }
    }

    private static bool IsInHands(Entity<InfiltratorRuleComponent> rule, TransformComponent xform)
    {
        return xform.MapUid is { } map && map == rule.Comp.BaseMap
            || xform.GridUid is { } grid && grid == rule.Comp.Shuttle;
    }

    private bool IsOutsider(EntityUid uid)
    {
        return !HasComp<InfiltratorComponent>(uid) && !HasComp<GhostComponent>(uid) && !TerminatingOrDeleted(uid);
    }

    private bool HasMind(EntityUid uid)
    {
        return TryComp<MindContainerComponent>(uid, out var container) && container.HasMind;
    }

    private bool IsAlive(EntityUid uid)
    {
        return TryComp<MobStateComponent>(uid, out var state) && !_mobState.IsDead(uid, state);
    }

    private bool IsDocked(EntityUid? shuttle)
    {
        var query = EntityQueryEnumerator<DockingComponent, TransformComponent>();
        while (query.MoveNext(out _, out var dock, out var xform))
        {
            if (dock.Docked && xform.GridUid == shuttle)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Sends somebody to a safe place on the station.
    /// </summary>
    public bool TryReturn(Entity<InfiltratorRuleComponent> rule, EntityUid uid)
    {
        if (GetReturnPoint() is not { } destination)
        {
            Log.Warning($"There is no place on the station to return {ToPrettyString(uid)} to");
            return false;
        }

        _buckle.TryUnbuckle(uid, uid, popup: false);
        _buckle.Unbuckle(uid, null);
        while (_container.TryGetContainingContainer((uid, null, null), out var container))
        {
            if (!_container.Remove(uid, container, force: true))
                return false;
        }

        if (TryComp<PullableComponent>(uid, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(uid, pullable);

        if (TryComp<PullerComponent>(uid, out var puller) && TryComp<PullableComponent>(puller.Pulling, out var pulled))
            _pulling.TryStopPull(puller.Pulling.Value, pulled);

        SpawnAtPosition(SparksEffect, Transform(uid).Coordinates);
        _transform.SetCoordinates(uid, destination);
        _transform.AttachToGridOrMap(uid);
        SpawnAtPosition(SparksEffect, destination);
        _audio.PlayPvs(ArrivalSound, destination);

        rule.Comp.Captives.Remove(uid);
        _adminLog.Add(LogType.Teleport, LogImpact.Medium, $"{ToPrettyString(uid):player} was returned from the infiltrators of {ToPrettyString(rule):rule} to the station");
        if (HasComp<ActorComponent>(uid))
            _antag.SendBriefing(uid, Loc.GetString("infiltrator-captive-returned"), Color.Orange, null);

        return true;
    }

    private EntityCoordinates? GetReturnPoint()
    {
        // Prefer arrivals, then the workplaces, then any floor with air.
        return PickSpawnPoint(SpawnPointType.LateJoin)
            ?? PickSpawnPoint(SpawnPointType.Job)
            ?? PickRandomFloor()
            ?? PickAnyFloor();
    }

    private EntityCoordinates? PickSpawnPoint(SpawnPointType type)
    {
        _points.Clear();
        var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var point, out var xform))
        {
            if (point.SpawnType == type && HasComp<StationEventEligibleComponent>(_station.GetOwningStation(uid, xform)))
                _points.Add(xform.Coordinates);
        }

        _random.Shuffle(_points);
        foreach (var point in _points)
        {
            if (IsSafe(point))
                return point;
        }

        return null;
    }

    private EntityCoordinates? PickRandomFloor()
    {
        const int attempts = 50;

        EntityCoordinates? fallback = null;
        for (var i = 0; i < attempts; i++)
        {
            if (!_station.TryFindRandomTile<StationEventEligibleComponent>(out _, out _, out _, out var coordinates))
                continue;

            if (IsSafe(coordinates))
                return coordinates;

            fallback = coordinates;
        }

        return fallback;
    }

    /// <summary>
    /// Goes through the whole station, because even a ruined one is better than being stuck in the base.
    /// </summary>
    private EntityCoordinates? PickAnyFloor()
    {
        if (!_station.TryGetRandomStation<StationEventEligibleComponent>(out var station)
            || _station.GetLargestGrid(station.Value.Owner) is not { } grid
            || !TryComp<MapGridComponent>(grid, out var gridComp))
        {
            return null;
        }

        EntityCoordinates? fallback = null;
        foreach (var tile in _map.GetAllTiles(grid, gridComp))
        {
            var coordinates = _map.GridTileToLocal(grid, gridComp, tile.GridIndices);
            if (IsSafe(coordinates))
                return coordinates;

            if (fallback == null || !_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                fallback = coordinates;
        }

        return fallback;
    }

    private bool IsSafe(EntityCoordinates coordinates)
    {
        if (!_turf.TryGetTileRef(coordinates, out var tile)
            || _turf.IsSpace(tile.Value)
            || _turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask))
        {
            return false;
        }

        return _atmosphere.GetTileMixture(tile.Value.GridUid, null, tile.Value.GridIndices) is { } air
            && air.Pressure >= Atmospherics.HazardLowPressure;
    }
}
