using Content.Server.Fluids.EntitySystems;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.Chemistry.Components;
using Content.Shared.EntityEffects;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class ReagentCloudSystem : EntityEffectSystem<TransformComponent, ReagentCloud>
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SmokeSystem _smoke = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<ReagentCloud> args)
    {
        var cloud = Spawn(args.Effect.Entity, _transform.GetMapCoordinates(entity, entity.Comp));
        _transform.AnchorEntity(cloud);
        var solution = new Solution(args.Effect.Solution);
        _smoke.StartSmoke(cloud, solution, (float) args.Effect.Duration.TotalSeconds, args.Effect.Spread);
    }
}
