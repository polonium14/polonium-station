using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class PulledEffectsSystem : EntityEffectSystem<PullerComponent, PulledEffects>
{
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    protected override void Effect(Entity<PullerComponent> entity, ref EntityEffectEvent<PulledEffects> args)
    {
        if (entity.Comp.Pulling is not { } pulled
            || !_mobState.IsAlive(pulled) && !_mobState.IsCritical(pulled))
        {
            return;
        }

        _effects.ApplyEffects(pulled, args.Effect.Effects, 1f, entity);
        _effects.ApplyEffects(entity, args.Effect.SelfEffects, 1f, entity);
    }
}
