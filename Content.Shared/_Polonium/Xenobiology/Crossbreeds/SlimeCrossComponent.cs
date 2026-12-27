using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crossbreed of two slime breeds, made in a slime compressor.
/// </summary>
[RegisterComponent, Access(typeof(SlimeCrossSystem))]
public sealed partial class SlimeCrossComponent : Component
{
    [DataField(required: true)]
    public ProtoId<SlimeCrossFamilyPrototype> Family;
}
