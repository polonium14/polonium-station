using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map.Components;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class SpawnAroundSystem : EntityEffectSystem<TransformComponent, SpawnAround>
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnAround> args)
    {
        if (entity.Comp.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var origin = _transform.GetMapCoordinates(entity, entity.Comp);
        var center = _map.TileIndicesFor(gridUid, grid, origin);
        var max = args.Effect.MaxRadius;
        for (var x = -max; x <= max; x++)
        {
            for (var y = -max; y <= max; y++)
            {
                // Rounded, so that a ring has no gaps.
                var distance = MathF.Round(MathF.Sqrt(x * x + y * y));
                if (distance < args.Effect.MinRadius || distance > max)
                    continue;

                var tile = center + new Vector2i(x, y);
                if (!_map.TryGetTileRef(gridUid, grid, tile, out var tileRef)
                    || tileRef.Tile.IsEmpty
                    || _turf.IsTileBlocked(tileRef, CollisionGroup.Impassable))
                {
                    continue;
                }

                var coords = _map.GridTileToLocal(gridUid, grid, tile);
                if (_examine.InRangeUnOccluded(origin, _transform.ToMapCoordinates(coords), max + 1f, null))
                    Spawn(args.Effect.Entity, coords);
            }
        }
    }
}
