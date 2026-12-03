using System.Numerics;
using Content.Client.Replay.Spectator;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Client._Polonium.Replay;

public sealed partial class ReplayViewerSystem
{
    [Dependency] private SharedMapSystem _map = default!;

    private MapCoordinates _cameraPosition = MapCoordinates.Nullspace;
    private EntityUid? _followObserver;
    private MapCoordinates _followPosition = MapCoordinates.Nullspace;
    private NetEntity? _followNet;
    private bool _refollowPending;

    /// <summary>
    /// The free-flying replay ghost, if the viewer is not looking through someone's eyes.
    /// </summary>
    public EntityUid? GetObserver()
    {
        if (_player.LocalEntity is not { } local || !IsClientSide(local) || !HasComp<ReplaySpectatorComponent>(local))
            return null;

        return local;
    }

    public EntityUid? GetFollowTarget()
    {
        if (GetObserver() is not { } observer)
            return null;

        var parent = Transform(observer).ParentUid;
        if (!parent.IsValid() || HasComp<MapGridComponent>(parent) || HasComp<MapComponent>(parent))
            return null;

        return parent;
    }

    /// <summary>
    /// The entity whose eyes the viewer is looking through.
    /// </summary>
    public EntityUid? GetPovTarget()
    {
        if (!Active || GetObserver() != null)
            return null;

        return _player.LocalEntity;
    }

    public void Follow(EntityUid target)
    {
        if (!Active || !Exists(target) || Transform(target).MapID == MapId.Nullspace)
            return;

        _refollowPending = false;
        var coords = new EntityCoordinates(target, Vector2.Zero);
        if (GetObserver() is { } observer)
            _transform.SetCoordinates(observer, coords);
        else
            _spectator.SpawnSpectatorGhost(coords, false);

        UpdateFollowPosition();
    }

    /// <summary>
    /// Whether the viewer can look through the eyes of this entity. Grids and maps have none.
    /// </summary>
    public bool CanSpectate(EntityUid target)
    {
        return !HasComp<MapGridComponent>(target) && !HasComp<MapComponent>(target);
    }

    public void Spectate(EntityUid target)
    {
        if (!Active || !Exists(target) || target == _player.LocalEntity || !CanSpectate(target))
            return;

        ForgetFollow();
        _spectator.SpectateEntity(target);
    }

    public void FreeCamera()
    {
        if (!Active)
            return;

        ForgetFollow();
        if (GetObserver() is { } observer)
        {
            if (GetFollowTarget() != null)
                _transform.AttachToGridOrMap(observer);

            return;
        }

        if (_player.LocalEntity is { } local && Exists(local))
            _spectator.SpawnSpectatorGhost(new EntityCoordinates(local, Vector2.Zero), true);
        else
            _spectator.SetSpectatorPosition(default);
    }

    public void MoveCameraTo(EntityCoordinates coords)
    {
        if (!Active || !coords.IsValid(EntityManager))
            return;

        ForgetFollow();
        if (GetObserver() is { } observer)
        {
            _transform.SetCoordinates(observer, coords);
            _transform.AttachToGridOrMap(observer);
            return;
        }

        _spectator.SpawnSpectatorGhost(coords, true);
    }

    private void UpdateCamera()
    {
        UpdateFollowPosition();
        _cameraPosition = _eye.CurrentEye.Position;
    }

    private void OnAfterSetTick()
    {
        _refollowPending = _followNet != null;
    }

    private void ForgetFollow()
    {
        _followObserver = null;
        _followNet = null;
        _refollowPending = false;
    }

    private void UpdateFollowPosition()
    {
        if (GetObserver() is not { } observer)
        {
            ForgetFollow();
            return;
        }

        if (GetFollowTarget() is { } target)
        {
            var position = _transform.GetMapCoordinates(target);
            if (position.MapId != MapId.Nullspace)
            {
                _followObserver = observer;
                _followNet = GetNetEntity(target);
                _followPosition = position;
                _refollowPending = false;
                return;
            }
        }

        // Jumping back past the moment the target appeared recreates it and replaces the observer with a free one.
        if (_refollowPending)
        {
            if (_playback.ScrubbingTarget != null)
                return;

            _refollowPending = false;
            if (observer != _followObserver
                && TryGetEntity(_followNet, out var again)
                && Transform(again.Value).MapID != MapId.Nullspace)
            {
                Follow(again.Value);
                return;
            }
        }

        // A deleted entity takes its children to nullspace before letting go of them, which would leave the camera in the void.
        if (_followObserver == observer && Transform(observer).MapID == MapId.Nullspace)
        {
            if (_map.MapExists(_followPosition.MapId))
                _transform.SetMapCoordinates(observer, _followPosition);
            else
                _spectator.SetSpectatorPosition(default);
        }

        _followObserver = null;
        _followNet = null;
    }
}
