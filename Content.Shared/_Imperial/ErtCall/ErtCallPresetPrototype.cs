using Robust.Shared.Audio; // Polonium
using Robust.Shared.Prototypes;

namespace Content.Shared._Imperial.ErtCall;

[Prototype("ertCall")]
public sealed partial class ErtCallPresetPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField("path")] public string Path { get; set; } = string.Empty;

    [DataField("desc")] public string Desc { get; set; } = string.Empty;

    // Polonium: presets that are not an ERT have their own announcement
    /// <summary>
    /// Announcement played to everyone when the shuttle is sent.
    /// </summary>
    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/_Polonium/ErtCall/yesert.ogg");
    // Polonium end
}
