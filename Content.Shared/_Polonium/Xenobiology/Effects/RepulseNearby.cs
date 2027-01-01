using Content.Shared.EntityEffects;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Throws everything loose around the target away from it, or towards it if the speed is negative.
/// </summary>
public sealed partial class RepulseNearby : EntityEffectBase<RepulseNearby>
{
    [DataField(required: true)]
    public float Speed;

    [DataField]
    public float Range = 5f;
}
