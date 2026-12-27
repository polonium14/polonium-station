using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class SpawnSlimeSystem : EntityEffectSystem<TransformComponent, SpawnSlime>
{
    [Dependency] private XenoSlimeSystem _slime = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnSlime> args)
    {
        _slime.SpawnSlime(args.Effect.Breed, entity, args.User);
    }
}
