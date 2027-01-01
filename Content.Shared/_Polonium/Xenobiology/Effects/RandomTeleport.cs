using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Throws the target to a random free spot on the same grid.
/// </summary>
public sealed partial class RandomTeleport : EntityEffectBase<RandomTeleport>
{
    [DataField]
    public float MinDistance = 5f;

    [DataField]
    public float MaxDistance = 15f;

    [DataField]
    public EntProtoId Effect = "EffectFlashBluespace";
}
