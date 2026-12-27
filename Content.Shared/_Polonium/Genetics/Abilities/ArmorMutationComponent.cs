using Content.Shared.Damage;

namespace Content.Shared._Polonium.Genetics.Abilities;

/// <summary>
/// Changes the damage taken by the mutated mob.
/// </summary>
[RegisterComponent]
public sealed partial class ArmorMutationComponent : Component
{
    [DataField(required: true)]
    public DamageModifierSet Modifiers = default!;
}
