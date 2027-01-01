using Content.Shared.DoAfter;
using Content.Shared.Radio;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// A device that is plugged into a station AI core and takes the AI over after a while.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AiHijackDeviceComponent : Component
{
    /// <summary>
    /// How long it takes to plug the device in.
    /// </summary>
    [DataField]
    public TimeSpan AttachDelay = TimeSpan.FromSeconds(5.5);

    /// <summary>
    /// How long it takes a crew member to unplug the device.
    /// </summary>
    [DataField]
    public TimeSpan DetachDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long the device has to stay plugged in.
    /// </summary>
    [DataField]
    public TimeSpan HijackTime = TimeSpan.FromMinutes(4);

    /// <summary>
    /// How often the AI gets a warning and the device can be heard.
    /// </summary>
    [DataField]
    public TimeSpan WarningInterval = TimeSpan.FromSeconds(40);

    /// <summary>
    /// The law put above all the others.
    /// </summary>
    [DataField]
    public LocId Law = "ai-hijack-law";

    /// <summary>
    /// The channel the taken over AI can use.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype> Channel = "Syndicate";

    [DataField]
    public SoundSpecifier WarningSound = new SoundPathSpecifier("/Audio/Machines/beep.ogg");

    [DataField]
    public SoundSpecifier LawSound = new SoundPathSpecifier("/Audio/Misc/cryo_warning.ogg");
}

/// <summary>
/// Added to a station AI core while a <see cref="AiHijackDeviceComponent"/> is plugged into it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class AiHijackInProgressComponent : Component
{
    [ViewVariables]
    public EntityUid Device;

    /// <summary>
    /// The AI that was in the core when the device was plugged in.
    /// </summary>
    [ViewVariables]
    public EntityUid Ai;

    /// <summary>
    /// Who plugged the device in, for the admin log.
    /// </summary>
    [ViewVariables]
    public EntityUid User;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan FinishAt;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWarning;
}

[Serializable, NetSerializable]
public sealed partial class AiHijackAttachDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class AiHijackDetachDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Broadcast when a station AI was taken over.
/// </summary>
[ByRefEvent]
public readonly record struct AiHijackedEvent(EntityUid Ai, EntityUid Device);
