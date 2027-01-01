using Content.Server.Polymorph.Systems;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class RandomPolymorphSystem : EntityEffectSystem<MetaDataComponent, RandomPolymorph>
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<RandomPolymorph> args)
    {
        if (args.Effect.Prototypes.Count > 0)
            _polymorph.PolymorphEntity(entity, _random.Pick(args.Effect.Prototypes));
    }
}
