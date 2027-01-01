using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class CalmSlimeSystem : EntityEffectSystem<XenoSlimeComponent, CalmSlime>
{
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private XenoSlimeBehaviorSystem _behavior = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    protected override void Effect(Entity<XenoSlimeComponent> entity, ref EntityEffectEvent<CalmSlime> args)
    {
        _behavior.Calm(entity);

        var missing = entity.Comp.HuntPeopleHunger - _slime.GetHunger(entity);
        if (missing > 0f && TryComp<SatiationComponent>(entity, out var satiation))
            _satiation.ModifyValue((entity, satiation), SatiationSystem.Hunger, missing);
    }
}
