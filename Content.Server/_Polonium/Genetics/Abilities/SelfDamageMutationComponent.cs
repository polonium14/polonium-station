using Content.Shared.Damage;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Using the action of the mutation hurts the mutated mob.
/// </summary>
[RegisterComponent, Access(typeof(SelfDamageMutationSystem))]
public sealed partial class SelfDamageMutationComponent : Component
{
    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// Chance for the damage to happen.
    /// </summary>
    [DataField]
    public float Chance = 1f;

    [DataField]
    public LocId? Popup;
}
