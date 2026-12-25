using System.Numerics;
using Content.Server.Salvage;
using Content.Server.Salvage.Magnet;
using Content.Shared.Station.Systems;
using Content.Shared._Polonium.Salvage;
using Content.Shared.Alert;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Robust.Server.Physics;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Salvage;

/// <summary>
/// Lets objects of the salvage magnet drift away from the station when the magnet lets go of them,
/// and deletes them once they are far away and nobody alive is aboard.
/// </summary>
public sealed partial class MagnetDriftSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;

    [Dependency] private EntityQuery<MagnetObjectComponent> _objectQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    private static readonly LocId ReleasedAnnouncement = "magnet-object-released-announcement";
    private static readonly ProtoId<AlertPrototype> HoldAlert = "MagnetObjectHold";
    private static readonly ProtoId<AlertPrototype> MooredAlert = "MagnetObjectMoored";

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private TimeSpan _nextUpdate;
    private readonly HashSet<EntityUid> _occupied = new();
    private readonly List<EntityUid> _toDelete = new();
    private readonly HashSet<EntityUid> _survivors = new();
    private readonly List<(EntityUid Uid, Vector2 Position, Angle Rotation)> _rescued = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SalvageMagnetActivatedEvent>(OnMagnetActivated);
        SubscribeLocalEvent<SalvageMagnetDriftComponent, SalvageMagnetReleaseEvent>(OnMagnetRelease);

        SubscribeLocalEvent<MagnetObjectComponent, TileFrictionEvent>(OnTileFriction);
        SubscribeLocalEvent<MagnetObjectComponent, GridSplitEvent>(OnGridSplit);
        SubscribeLocalEvent<MagnetObjectComponent, ComponentShutdown>(OnObjectShutdown);

        InitializeMooring();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        UpdateMooring();
        UpdateRams(now);
        UpdateFuses(now);
        UpdateThrust(now, frameTime);

        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;
        UpdatePlayers();
        UpdateHoldWarnings(now);
        UpdateBuoys(now);
        UpdateObjects(now);
    }

    private void OnMagnetActivated(ref SalvageMagnetActivatedEvent args)
    {
        var station = _station.GetOwningStation(args.Magnet);

        if (!TryComp<SalvageMagnetDataComponent>(station, out var data) ||
            !TryComp<SalvageMagnetDriftComponent>(station, out var drift) ||
            data.ActiveEntities == null ||
            data.EndTime is not { } end)
        {
            return;
        }

        drift.HoldWarned = end - _timing.CurTime <= drift.HoldWarning;

        foreach (var grid in data.ActiveEntities)
        {
            var obj = EnsureComp<MagnetObjectComponent>(grid);
            obj.Station = station.Value;
            obj.State = MagnetObjectState.Held;
            Dirty(grid, obj);
        }
    }

    private void OnMagnetRelease(Entity<SalvageMagnetDriftComponent> ent, ref SalvageMagnetReleaseEvent args)
    {
        if (!TryComp<SalvageMagnetDataComponent>(ent, out var data) || data.ActiveEntities == null)
            return;

        var released = false;
        for (var i = data.ActiveEntities.Count - 1; i >= 0; i--)
        {
            var grid = data.ActiveEntities[i];

            if (!_objectQuery.TryComp(grid, out var obj) || obj.State != MagnetObjectState.Held)
                continue;

            data.ActiveEntities.RemoveAt(i);
            StartDrift((grid, obj));
            released = true;
        }

        if (released)
            AnnounceToSupply(ent, ReleasedAnnouncement);
    }

    private void OnTileFriction(Entity<MagnetObjectComponent> ent, ref TileFrictionEvent args)
    {
        if (ent.Comp.State == MagnetObjectState.Drifting && _timing.CurTime < ent.Comp.DriftEnd)
            args.Modifier = 0f;
    }

    private void OnGridSplit(Entity<MagnetObjectComponent> ent, ref GridSplitEvent args)
    {
        var data = CompOrNull<SalvageMagnetDataComponent>(ent.Comp.Station);

        foreach (var grid in args.NewGrids)
        {
            var piece = EnsureComp<MagnetObjectComponent>(grid);
            piece.Station = ent.Comp.Station;
            piece.State = ent.Comp.State;
            piece.DriftStart = ent.Comp.DriftStart;
            piece.DriftEnd = ent.Comp.DriftEnd;
            piece.DriftDirection = ent.Comp.DriftDirection;
            Dirty(grid, piece);

            if (piece.State == MagnetObjectState.Held)
                data?.ActiveEntities?.Add(grid);
        }

        if (ent.Comp.State == MagnetObjectState.Moored)
            KeepBuoyPieceMoored(ent, args.NewGrids);
    }

    private void OnObjectShutdown(Entity<MagnetObjectComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Comp.Station))
            return;

        if (TryComp<SalvageMagnetDriftComponent>(ent.Comp.Station, out var drift) && drift.MooredObject == ent.Owner)
        {
            drift.MooredObject = null;
            Dirty(ent.Comp.Station, drift);
        }

        if (TryComp<SalvageMagnetDataComponent>(ent.Comp.Station, out var data))
            data.ActiveEntities?.Remove(ent);
    }

    private void StartDrift(Entity<MagnetObjectComponent> ent)
    {
        var driftTime = CompOrNull<SalvageMagnetDriftComponent>(ent.Comp.Station)?.DriftTime ?? TimeSpan.Zero;

        ent.Comp.State = MagnetObjectState.Drifting;
        ent.Comp.Buoy = null;
        ent.Comp.DriftStart = _timing.CurTime;
        ent.Comp.DriftEnd = _timing.CurTime + driftTime;
        ent.Comp.DriftDirection = GetDriftDirection(ent);
        Dirty(ent);
    }

    private Vector2 GetDriftDirection(Entity<MagnetObjectComponent> ent)
    {
        var center = GetWorldBounds(ent).Center;

        if (_station.GetLargestGrid(ent.Comp.Station) is { } stationGrid &&
            Transform(stationGrid).MapID == Transform(ent).MapID)
        {
            var stationBounds = GetWorldBounds(stationGrid);
            var away = center - stationBounds.ClosestPoint(center);

            if (away.LengthSquared() < 1f)
                away = center - stationBounds.Center;

            if (away.LengthSquared() > 0.01f)
                return Vector2.Normalize(away);
        }

        return _random.NextAngle().ToVec();
    }

    private Box2 GetWorldBounds(EntityUid grid)
    {
        var local = _gridQuery.TryComp(grid, out var gridComp) ? gridComp.LocalAABB : new Box2();
        return _transform.GetWorldMatrix(grid).TransformBox(local);
    }

    private void UpdateThrust(TimeSpan now, float frameTime)
    {
        var query = EntityQueryEnumerator<MagnetObjectComponent, PhysicsComponent>();

        while (query.MoveNext(out var uid, out var obj, out var body))
        {
            if (obj.State != MagnetObjectState.Drifting ||
                now >= obj.DriftEnd ||
                !TryComp<SalvageMagnetDriftComponent>(obj.Station, out var drift))
            {
                continue;
            }

            var acceleration = drift.DriftSpeed / (float) Math.Max(drift.AccelerationTime.TotalSeconds, 0.1);
            var targetSpeed = MathF.Min(drift.DriftSpeed, acceleration * (float) (now - obj.DriftStart).TotalSeconds);
            var speedUp = targetSpeed - Vector2.Dot(body.LinearVelocity, obj.DriftDirection);

            if (speedUp <= 0f)
                continue;

            // Capped like a weak thruster, so an object that hits something pushes it gently instead of bulldozing it.
            speedUp = MathF.Min(speedUp, acceleration * frameTime);
            _physics.ApplyLinearImpulse(uid, obj.DriftDirection * speedUp * body.Mass, body: body);
        }
    }

    private void UpdatePlayers()
    {
        _occupied.Clear();
        var query = EntityQueryEnumerator<ActorComponent, MobStateComponent, AlertsComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out _, out var mobState, out var alerts, out var xform))
        {
            MagnetObjectComponent? obj = null;

            if (!_mobState.IsDead(uid, mobState) && xform.GridUid is { } grid && _objectQuery.TryComp(grid, out obj))
                _occupied.Add(grid);

            UpdateAlerts((uid, alerts), obj);
        }
    }

    /// <summary>
    /// Shows a countdown to everyone aboard a held or pinned object: the magnet's while it holds the object, the buoy's while it pins it.
    /// </summary>
    private void UpdateAlerts(Entity<AlertsComponent> player, MagnetObjectComponent? obj)
    {
        (TimeSpan, TimeSpan)? hold = null;
        (TimeSpan, TimeSpan)? moored = null;

        if (obj?.State == MagnetObjectState.Held &&
            TryComp<SalvageMagnetDataComponent>(obj.Station, out var data) &&
            data.EndTime is { } end)
        {
            hold = (end - data.ActiveTime, end);
        }
        else if (obj?.State == MagnetObjectState.Moored && TryComp<MooringBuoyComponent>(obj.Buoy, out var buoy))
        {
            moored = (buoy.PinnedAt, buoy.PinnedUntil);
        }

        SetAlert(player, HoldAlert, hold);
        SetAlert(player, MooredAlert, moored);
    }

    private void SetAlert(Entity<AlertsComponent> player, ProtoId<AlertPrototype> alert, (TimeSpan, TimeSpan)? cooldown)
    {
        if (cooldown != null)
            _alerts.ShowAlert(player.AsNullable(), alert, cooldown: cooldown);
        else
            _alerts.ClearAlert(player.AsNullable(), alert);
    }

    private void UpdateObjects(TimeSpan now)
    {
        _toDelete.Clear();
        var query = EntityQueryEnumerator<MagnetObjectComponent>();

        while (query.MoveNext(out var uid, out var obj))
        {
            if (obj.State == MagnetObjectState.Drifting && now >= obj.DriftEnd && !_occupied.Contains(uid))
                _toDelete.Add(uid);
        }

        foreach (var uid in _toDelete)
        {
            DeleteObject(uid);
        }
    }

    private void UpdateHoldWarnings(TimeSpan now)
    {
        var query = EntityQueryEnumerator<SalvageMagnetDriftComponent, SalvageMagnetDataComponent>();

        while (query.MoveNext(out var uid, out var drift, out var data))
        {
            if (drift.HoldWarned ||
                data.ActiveEntities is not { Count: > 0 } ||
                data.EndTime is not { } end ||
                end <= now ||
                end - now > drift.HoldWarning)
            {
                continue;
            }

            drift.HoldWarned = true;
            AnnounceToSupply(uid, drift.HoldWarningMessage);
        }
    }

    /// <summary>
    /// Deletes a magnet object, moving bodies, ghosts and anything with a mind off it first so they stay in space.
    /// </summary>
    private void DeleteObject(EntityUid grid)
    {
        var restricted = EntityQueryEnumerator<SalvageMobRestrictionsComponent, MobStateComponent>();
        while (restricted.MoveNext(out var uid, out var restriction, out var mobState))
        {
            if (restriction.LinkedEntity == grid && _mobState.IsAlive(uid, mobState))
                QueueDel(uid);
        }

        _survivors.Clear();

        var mobs = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (mobs.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid && !HasComp<SalvageMobRestrictionsComponent>(uid))
                _survivors.Add(uid);
        }

        var actors = EntityQueryEnumerator<ActorComponent, TransformComponent>();
        while (actors.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid)
                _survivors.Add(uid);
        }

        var minds = EntityQueryEnumerator<MindContainerComponent, TransformComponent>();
        while (minds.MoveNext(out var uid, out var mind, out var xform))
        {
            if (mind.HasMind && xform.GridUid == grid)
                _survivors.Add(uid);
        }

        _rescued.Clear();

        foreach (var uid in _survivors)
        {
            if (CarriedBySurvivor(uid, grid))
                continue;

            var (position, rotation) = _transform.GetWorldPositionRotation(uid);
            _rescued.Add((uid, position, rotation));
        }

        var map = Transform(grid).MapUid;

        // Can't move them straight to the map while the grid exists, grid traversal would put them back on it.
        foreach (var (uid, _, _) in _rescued)
        {
            _container.TryRemoveFromContainer(uid, true);
            _transform.DetachEntity(uid, Transform(uid));
        }

        Del(grid);

        if (map == null)
            return;

        foreach (var (uid, position, rotation) in _rescued)
        {
            _transform.SetCoordinates(uid, Transform(uid), new EntityCoordinates(map.Value, position), rotation);
        }
    }

    private bool CarriedBySurvivor(EntityUid uid, EntityUid grid)
    {
        var parent = Transform(uid).ParentUid;

        while (parent.IsValid() && parent != grid)
        {
            if (_survivors.Contains(parent))
                return true;

            parent = Transform(parent).ParentUid;
        }

        return false;
    }
}
