using System.Numerics;
using Content.Shared.Movement.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;

namespace Content.Shared._Polonium.PulseDemon;

/// <summary>
/// Keeps pulse demons in the cables. It only corrects the velocity the player's input gave,
/// so the client predicts it like any other movement.
/// </summary>
public sealed partial class PulseDemonMovementController : VirtualController
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPulseDemonSystem _demon = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    public override void Initialize()
    {
        UpdatesAfter.Add(typeof(SharedMoverController));
        base.Initialize();
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        var query = EntityQueryEnumerator<PulseDemonComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var demon, out var body, out var xform))
        {
            if (prediction && !body.Predict || body.LinearVelocity == Vector2.Zero)
                continue;

            var velocity = Contain((uid, demon), body.LinearVelocity, xform, frameTime);
            PhysicsSystem.SetLinearVelocity(uid, velocity, body: body);
        }
    }

    private Vector2 Contain(Entity<PulseDemonComponent> ent, Vector2 velocity, TransformComponent xform, float frameTime)
    {
        // There are no cables in open space.
        if (xform.GridUid is not { } gridUid || xform.ParentUid != gridUid || !_gridQuery.TryComp(gridUid, out var gridComp))
            return Vector2.Zero;

        var grid = new Entity<MapGridComponent>(gridUid, gridComp);
        var position = xform.LocalPosition;
        var current = _map.LocalToTile(gridUid, gridComp, xform.Coordinates);

        if (ent.Comp.SelfSustaining && velocity.Length() > ent.Comp.OffCableSpeed && !_demon.HasCable(grid, current))
            velocity = velocity.Normalized() * ent.Comp.OffCableSpeed;

        var gridRotation = _transform.GetWorldRotation(gridUid);
        var local = (-gridRotation).RotateVec(velocity);

        // One axis at a time, so that it slides along the edge instead of getting stuck on it, and never cuts a corner.
        if (!CanMove(ent, grid, current, position, new Vector2(local.X, 0f), frameTime))
            local.X = 0f;

        position.X += local.X * frameTime;
        if (!CanMove(ent, grid, current, position, new Vector2(0f, local.Y), frameTime))
            local.Y = 0f;

        return gridRotation.RotateVec(local);
    }

    private bool CanMove(Entity<PulseDemonComponent> ent, Entity<MapGridComponent> grid, Vector2i current, Vector2 position, Vector2 velocity, float frameTime)
    {
        if (velocity == Vector2.Zero)
            return true;

        var ahead = position + velocity * frameTime + Vector2.Normalize(velocity) * ent.Comp.EdgeMargin;
        var size = grid.Comp.TileSize;
        var tile = new Vector2i((int) MathF.Floor(ahead.X / size), (int) MathF.Floor(ahead.Y / size));
        return tile == current || _demon.CanEnter(ent, grid, tile);
    }
}
