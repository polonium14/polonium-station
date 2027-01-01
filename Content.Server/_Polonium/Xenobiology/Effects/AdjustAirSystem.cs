using Content.Server.Atmos.EntitySystems;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.Atmos;
using Content.Shared.EntityEffects;
using Robust.Shared.Map.Components;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class AdjustAirSystem : EntityEffectSystem<TransformComponent, AdjustAir>
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<AdjustAir> args)
    {
        if (entity.Comp.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var radius = args.Effect.Radius;
        var center = _map.TileIndicesFor(gridUid, grid, _transform.GetMapCoordinates(entity, entity.Comp));
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                if (x * x + y * y > radius * radius)
                    continue;

                // Space and walls have no air that could be changed.
                var tile = center + new Vector2i(x, y);
                if (_atmosphere.GetTileMixture(gridUid, null, tile, true) is { Immutable: false } air)
                    Adjust((gridUid, grid), tile, air, args.Effect);
            }
        }
    }

    private void Adjust(Entity<MapGridComponent> grid, Vector2i tile, GasMixture air, AdjustAir effect)
    {
        if (effect.Restore)
        {
            air.Clear();
            air.AdjustMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
            air.AdjustMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
            air.Temperature = Atmospherics.T20C;
        }

        if (effect.Temperature is { } temperature && air.TotalMoles > 0f)
            air.Temperature = temperature;

        if (effect.Remove is not { } gas)
            return;

        var moles = air.GetMoles(gas);
        if (effect.Product is not { } product)
        {
            air.AdjustMoles(gas, -moles);
            return;
        }

        var count = (int) (moles / effect.MolesPerProduct);
        air.AdjustMoles(gas, -count * effect.MolesPerProduct);
        for (var i = 0; i < count; i++)
        {
            Spawn(product, _map.GridTileToLocal(grid, grid, tile));
        }
    }
}
