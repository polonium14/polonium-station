using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class BreakLightSystem : EntityEffectSystem<PoweredLightComponent, BreakLight>
{
    [Dependency] private SharedPoweredLightSystem _light = default!;

    protected override void Effect(Entity<PoweredLightComponent> entity, ref EntityEffectEvent<BreakLight> args)
    {
        _light.TryDestroyBulb(entity, entity.Comp, args.User);
    }
}
