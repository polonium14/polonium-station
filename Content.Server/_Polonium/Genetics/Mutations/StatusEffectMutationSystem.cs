using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.StatusEffectNew;

namespace Content.Server._Polonium.Genetics.Mutations;

public sealed partial class StatusEffectMutationSystem : EntitySystem
{
    [Dependency] private StatusEffectsSystem _status = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<StatusEffectMutationComponent> ent, ref MutationAddedEvent args)
    {
        foreach (var effect in ent.Comp.Effects)
        {
            _status.TrySetStatusEffectDuration(args.Target, effect);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<StatusEffectMutationComponent> ent, ref MutationRemovedEvent args)
    {
        foreach (var effect in ent.Comp.Effects)
        {
            _status.TryRemoveStatusEffect(args.Target, effect);
        }
    }
}
