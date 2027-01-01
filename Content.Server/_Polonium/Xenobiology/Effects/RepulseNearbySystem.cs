using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.RepulseAttract;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class RepulseNearbySystem : EntityEffectSystem<TransformComponent, RepulseNearby>
{
    [Dependency] private RepulseAttractSystem _repulse = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<RepulseNearby> args)
    {
        _repulse.TryRepulseAttract(_transform.GetMapCoordinates(entity), null, args.Effect.Speed, args.Effect.Range);
    }
}
