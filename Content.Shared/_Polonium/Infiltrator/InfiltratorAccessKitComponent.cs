using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// A single-use kit that writes the access and the title of a picked job on an ID card.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class InfiltratorAccessKitComponent : Component
{
    /// <summary>
    /// Jobs the kit can write.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> Jobs = new();

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Machines/id_swipe.ogg");
}
