using Content.Shared.Changeling;
using Content.Shared.Cloning.Events;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Weapons.Melee;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class MeleeRangeMutationSystem : EntitySystem
{
    [Dependency] private EntityQuery<MutationComponent> _query = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<MeleeRangeMutationComponent> ent, ref MutationAddedEvent args) => ChangeRange(args.Target, ent.Comp.Bonus);

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<MeleeRangeMutationComponent> ent, ref MutationRemovedEvent args) => ChangeRange(args.Target, -ent.Comp.Bonus);

    /// <summary>
    /// Cloning copies the changed weapon, but the clone doesn't have the mutation so it could never lose the bonus.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCloning(Entity<MeleeRangeMutationComponent> ent, ref CloningEvent args)
    {
        if (args.Settings.Components.Contains(Factory.GetComponentName<MeleeWeaponComponent>()))
            ChangeRange(args.CloneUid, -ent.Comp.Bonus);
    }

    /// <summary>
    /// The transformation replaced the weapon of the changeling, but it still has the mutation.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnTransform(Entity<MeleeRangeMutationComponent> ent, ref AfterChangelingTransformEvent args)
    {
        if (_query.CompOrNull(ent)?.Target is { } target)
            ChangeRange(target, ent.Comp.Bonus);
    }

    private void ChangeRange(EntityUid uid, float bonus)
    {
        if (!TryComp<MeleeWeaponComponent>(uid, out var melee))
            return;

        melee.Range += bonus;
        Dirty(uid, melee);
    }
}
