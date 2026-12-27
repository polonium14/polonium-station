using Robust.Shared.Audio;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Shows what there is to know about a slime or an extract.
/// </summary>
[RegisterComponent, Access(typeof(SlimeScannerSystem))]
public sealed partial class SlimeScannerComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Items/Medical/healthscanner.ogg");
}
