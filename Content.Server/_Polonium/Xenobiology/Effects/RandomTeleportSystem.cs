using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Teleportation.Systems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class RandomTeleportSystem : EntityEffectSystem<TransformComponent, RandomTeleport>
{
    [Dependency] private SharedRandomGridTeleportSystem _teleport = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<RandomTeleport> args)
    {
        if (entity.Comp.Anchored)
            return;

        var origin = entity.Comp.Coordinates;
        if (!_teleport.TryTeleportEntity(entity, origin, args.Effect.MinDistance, args.Effect.MaxDistance))
            return;

        Spawn(args.Effect.Effect, origin);
        Spawn(args.Effect.Effect, Transform(entity).Coordinates);
    }
}
