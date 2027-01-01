using Content.Shared.Damage;

namespace Content.Server._Polonium.Genetics.Infusion;

/// <summary>
/// The mob breathes without any gas, but oxygen can be bad for it.
/// </summary>
[RegisterComponent, Access(typeof(OxygenIntolerantSystem))]
public sealed partial class OxygenIntolerantComponent : Component
{
    /// <summary>
    /// How much of the breath can be oxygen, as pressure in kPa.
    /// The mob breathes with its lungs above this and also takes damage. Null if it doesn't care.
    /// </summary>
    [DataField]
    public float? MaxPressure;

    /// <summary>
    /// Damage for every breath with too much oxygen.
    /// </summary>
    [DataField]
    public DamageSpecifier Damage = new();

    /// <summary>
    /// Saturation given by a breath without oxygen.
    /// </summary>
    [DataField]
    public float Saturation = 5f;
}
