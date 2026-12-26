using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Reads how someone died from their opened chest and prints a report. On a closed body it works as a health analyzer,
/// but only on the dead.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AutopsyScannerComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId Report = "AutopsyReportPaper";

    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/short_print_and_rip.ogg");
}

[Serializable, NetSerializable]
public sealed partial class AutopsyDoAfterEvent : SimpleDoAfterEvent;
