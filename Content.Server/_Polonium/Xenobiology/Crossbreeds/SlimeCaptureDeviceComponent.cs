using Robust.Shared.Audio;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// An item that holds one creature without a mind.
/// </summary>
[RegisterComponent, Access(typeof(SlimeCaptureDeviceSystem))]
public sealed partial class SlimeCaptureDeviceComponent : Component
{
    public const string CreatureContainer = "creature";

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
}
