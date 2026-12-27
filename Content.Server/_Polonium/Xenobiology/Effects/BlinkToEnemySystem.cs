using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class BlinkToEnemySystem : EntityEffectSystem<XenoSlimeComponent, BlinkToEnemy>
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<XenoSlimeComponent> entity, ref EntityEffectEvent<BlinkToEnemy> args)
    {
        if (entity.Comp.Victim != null
            || entity.Comp.Enemy is not { } enemy
            || TerminatingOrDeleted(enemy)
            || !_examine.InRangeUnOccluded(entity.Owner, enemy, args.Effect.Range))
        {
            return;
        }

        Spawn(args.Effect.Effect, Transform(entity).Coordinates);
        _transform.DropNextTo(entity.Owner, enemy);
        Spawn(args.Effect.Effect, Transform(entity).Coordinates);
    }
}
