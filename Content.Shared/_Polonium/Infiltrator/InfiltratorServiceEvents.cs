using Robust.Shared.Audio;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// Raised on the buyer of the uplink service that announces a station event which never comes.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class InfiltratorFakeEventEvent : EntityEventArgs
{
    /// <summary>
    /// The announcement of the faked event. Some events only have a voiced one, then this is empty.
    /// </summary>
    [DataField]
    public LocId? Announcement;

    [DataField]
    public Color Color = Color.Gold;

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;
}

/// <summary>
/// Raised on the buyer of the uplink service that puts the name and the job from their ID card on the crew manifest.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class InfiltratorManifestSpoofEvent : EntityEventArgs;
