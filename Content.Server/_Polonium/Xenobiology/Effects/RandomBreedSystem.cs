using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class RandomBreedSystem : EntityEffectSystem<XenoSlimeComponent, RandomBreed>
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    protected override void Effect(Entity<XenoSlimeComponent> entity, ref EntityEffectEvent<RandomBreed> args)
    {
        _slime.SetBreed(entity, _random.Pick(args.Effect.Breeds));
    }
}
