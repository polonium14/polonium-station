using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// One end of a passage. Touching it takes a creature to the other end.
/// </summary>
[RegisterComponent, Access(typeof(SlimeTwinSystem))]
public sealed partial class SlimeTwinComponent : Component
{
    /// <summary>
    /// The other end. A new one looks for another of the same prototype that has none yet.
    /// </summary>
    [ViewVariables]
    public EntityUid? Twin;

    [DataField]
    public EntProtoId Effect = "EffectFlashBluespace";
}
