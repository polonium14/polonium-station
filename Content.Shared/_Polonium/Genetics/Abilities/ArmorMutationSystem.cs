using Content.Shared.Damage.Systems;
using Content.Shared.Damage;

namespace Content.Shared._Polonium.Genetics.Abilities;

public sealed partial class ArmorMutationSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnDamageModify(Entity<ArmorMutationComponent> ent, ref DamageModifyEvent args)
    {
        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, ent.Comp.Modifiers);
    }
}
