using System.Numerics;
using Content.Server._Polonium.Replicator.Components;
using Content.Server.Atmos.Components;
using Content.Server.Destructible;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.AlertLevel;
using Content.Shared.Camera;
using Content.Shared.Ghost;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Replicator.Colossus;

public sealed partial class ReplicatorColossusSystem
{
    private const float LaunchKickRange = 12f;
    private const float LaunchKickStrength = 2f;
    private const float LaunchThrowSpeed = 8f;

    private static readonly Direction[] CardinalDirections = [Direction.North, Direction.South, Direction.East, Direction.West];

    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCameraRecoilSystem _cameraRecoil = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TurfSystem _turf = default!;

    private readonly List<EntityUid> _anchored = new();
    private readonly HashSet<Entity<CameraRecoilComponent>> _cameras = new();
    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    private void InitializeLaunch()
    {
        SubscribeLocalEvent<ReplicatorColossusComponent, GhostRoleSpawnerUsedEvent>(OnSpawnerUsed);
        SubscribeLocalEvent<ReplicatorColossusComponent, PlayerAttachedEvent>(OnPlayerAttached);
    }

    private void UpdateLaunch()
    {
        var query = EntityQueryEnumerator<ReplicatorColossusLaunchComponent, ReplicatorColossusComponent>();
        while (query.MoveNext(out var uid, out var launch, out var colossus))
        {
            if (_timing.CurTime >= launch.EndTime)
                FinishLaunch((uid, colossus));
        }
    }

    private void OnSpawnerUsed(Entity<ReplicatorColossusComponent> ent, ref GhostRoleSpawnerUsedEvent args)
    {
        if (TryComp<ReplicatorShellComponent>(args.Spawner, out var shell))
            QueueDel(shell.Machine);

        StartLaunch(ent);
    }

    private void OnPlayerAttached(Entity<ReplicatorColossusComponent> ent, ref PlayerAttachedEvent args)
    {
        if (ent.Comp.LaunchSoundPlayed)
            return;

        ent.Comp.LaunchSoundPlayed = true;
        _audio.PlayGlobal(ent.Comp.LaunchSound, Filter.Broadcast(), true);
    }

    public void StartLaunch(Entity<ReplicatorColossusComponent> ent)
    {
        var launch = EnsureComp<ReplicatorColossusLaunchComponent>(ent);
        launch.StartTime = _timing.CurTime;
        launch.EndTime = _timing.CurTime + ent.Comp.LaunchDuration;
        Dirty(ent, launch);

        _physics.SetCanCollide(ent, false);

        if (ent.Comp.LaunchLight is { } light)
            SpawnAttachedTo(light, Transform(ent).Coordinates);
    }

    private void FinishLaunch(Entity<ReplicatorColossusComponent> ent)
    {
        RemCompDeferred<ReplicatorColossusLaunchComponent>(ent);

        var xform = Transform(ent);
        DemolishSurroundings(ent, xform);
        ThrowMobs(ent, xform);
        KickCameras(xform);
        _physics.SetCanCollide(ent, true);

        if (ent.Comp.LaunchEffect is { } effect)
            SpawnAttachedTo(effect, xform.Coordinates);

        Announce(Loc.GetString(ent.Comp.Announcement, ("location", GetLocation(ent))), playSound: false);

        if (_station.GetOwningStation(ent.Owner, xform) is { } station
            && TryComp<AlertLevelComponent>(station, out var alert)
            && !alert.IsLevelLocked)
        {
            _alertLevel.SetLevel((station, alert), ent.Comp.AlertLevel, playSound: false, announce: true, force: true);
        }
    }

    private void DemolishSurroundings(Entity<ReplicatorColossusComponent> ent, TransformComponent xform)
    {
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var origin = _transform.GetWorldPosition(xform);
        var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var reach = (int) MathF.Ceiling(ent.Comp.ClearRadius);
        for (var x = -reach; x <= reach; x++)
        {
            for (var y = -reach; y <= reach; y++)
            {
                var indices = center + new Vector2i(x, y);
                if (Vector2.Distance(_map.GridTileToWorldPos(gridUid, grid, indices), origin) <= ent.Comp.ClearRadius + 0.5f)
                    DemolishTile((gridUid, grid), indices);
            }
        }
    }

    private void DemolishTile(Entity<MapGridComponent> grid, Vector2i indices)
    {
        _anchored.Clear();
        _map.GetAnchoredEntities(grid, indices, _anchored);
        if (_anchored.Count == 0)
            return;

        var hull = BordersSpace(grid, indices);
        foreach (var uid in _anchored)
        {
            if (IsObstacle(uid) && !(hull && HasComp<AirtightComponent>(uid)))
                _destructible.DestroyEntity(uid);
        }
    }

    private bool IsObstacle(EntityUid uid)
    {
        return TryComp<PhysicsComponent>(uid, out var body)
            && body.CanCollide
            && body.Hard
            && (body.CollisionLayer & (int) CollisionGroup.MobMask) != 0
            && HasComp<DestructibleComponent>(uid)
            && !HasComp<ReplicatorNestComponent>(uid);
    }

    private bool BordersSpace(Entity<MapGridComponent> grid, Vector2i indices)
    {
        foreach (var direction in CardinalDirections)
        {
            if (!_map.TryGetTileRef(grid, grid, indices.Offset(direction), out var tile) || _turf.IsSpace(tile))
                return true;
        }

        return false;
    }

    private void ThrowMobs(Entity<ReplicatorColossusComponent> ent, TransformComponent xform)
    {
        var origin = _transform.GetWorldPosition(xform);

        _mobs.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, ent.Comp.ClearRadius, _mobs);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner || HasComp<ReplicatorComponent>(mob))
                continue;

            var direction = GetDirectionAway(_transform.GetWorldPosition(mob) - origin);
            _throwing.TryThrow(mob, direction * ent.Comp.LaunchThrowDistance, LaunchThrowSpeed, ent, 0f, recoil: false);
            _stun.TryKnockdown(mob.Owner, ent.Comp.LaunchKnockdown);
        }
    }

    private void KickCameras(TransformComponent xform)
    {
        var origin = _transform.GetWorldPosition(xform);

        _cameras.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, LaunchKickRange, _cameras);
        foreach (var camera in _cameras)
        {
            var away = _transform.GetWorldPosition(camera) - origin;
            var strength = 1f - Math.Clamp(away.Length() / LaunchKickRange, 0f, 1f);
            _cameraRecoil.KickCamera(camera, GetDirectionAway(away) * strength * LaunchKickStrength, camera.Comp);
        }
    }

    private Vector2 GetDirectionAway(Vector2 offset)
    {
        return offset.LengthSquared() < 0.01f ? _random.NextAngle().ToWorldVec() : Vector2.Normalize(offset);
    }
}
