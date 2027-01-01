using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Teleports a slime right next to the one it is chasing.
/// </summary>
public sealed partial class BlinkToEnemy : EntityEffectBase<BlinkToEnemy>
{
    [DataField]
    public float Range = 10f;

    [DataField]
    public EntProtoId Effect = "EffectFlashBluespace";
}
