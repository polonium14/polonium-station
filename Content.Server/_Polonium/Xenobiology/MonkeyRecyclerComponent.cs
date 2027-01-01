using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Turns dead monkeys back into cubes.
/// </summary>
[RegisterComponent, Access(typeof(MonkeyRecyclerSystem))]
public sealed partial class MonkeyRecyclerComponent : Component
{
    [DataField]
    public EntProtoId Cube = "MonkeyCube";

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Machines/blender.ogg");
}
