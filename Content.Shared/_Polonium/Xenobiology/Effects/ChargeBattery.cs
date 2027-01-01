using Content.Shared.EntityEffects;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Charges a battery, or the first one that is not full among the things a creature carries.
/// </summary>
public sealed partial class ChargeBattery : EntityEffectBase<ChargeBattery>
{
    /// <summary>
    /// How much of the full charge to add, from 0 to 1.
    /// </summary>
    [DataField]
    public float Fraction = 0.1f;
}
