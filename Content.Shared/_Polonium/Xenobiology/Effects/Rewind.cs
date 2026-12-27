using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// After a while, brings the target back to where it was and takes away the damage it has got since.
/// </summary>
public sealed partial class Rewind : EntityEffectBase<Rewind>
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId Effect = "EffectFlashBluespace";
}
