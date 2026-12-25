using Content.Shared._Polonium.Meme;
using Content.Shared.Chat;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Meme;

[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(MemeSystem))]
public sealed partial class MemeHostComponent : Component
{
    [ViewVariables]
    public EntityUid Meme;

    [ViewVariables]
    public bool Revealed;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? LastVoice;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? AbsentSince;

    [ViewVariables]
    public EntityUid? Captive;

    [ViewVariables]
    public EntityUid? CaptiveMind;

    [DataField]
    public EntProtoId ReleaseAction = "ActionMemeReleaseControl";

    [ViewVariables]
    public EntityUid? ReleaseActionEntity;

    [ViewVariables]
    public FixedPoint2 ControlDamage;
}

[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(MemeSystem))]
public sealed partial class MemeListenerComponent : Component
{
    [ViewVariables]
    public EntityUid Meme;

    [ViewVariables]
    public int Heard;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ForgetAt;
}

[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(MemeSystem))]
public sealed partial class MemeTraceComponent : Component
{
    [ViewVariables]
    public EntityUid Meme;

    [DataField]
    public float Growth;

    [DataField]
    public MemeDepth Depth;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextReply;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextGift;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextOffer;

    /// <summary>
    /// Units of the medicine used up while the person stays drowsy.
    /// </summary>
    [DataField]
    public float Dose;

    /// <summary>
    /// The person was infected when this treatment began and hasn't been given away by muttering yet.
    /// </summary>
    [ViewVariables]
    public bool Suspect;
}

[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(MemeSystem))]
public sealed partial class MemeMishearingComponent : Component
{
    [ViewVariables]
    public EntityUid Speaker;

    [ViewVariables]
    public EntityUid Victim;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan End;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextLine;

    [ViewVariables]
    public int Changes;

    /// <summary>
    /// Lines that haven't reached the victim yet, oldest first.
    /// </summary>
    [ViewVariables]
    public List<MemeHeldWords> Held = new();

    public int NextId;
}

public sealed class MemeHeldWords
{
    public int Id;
    public ChatChannel Channel;
    public float Distance;
    public string Real = string.Empty;
    public string Text = string.Empty;
    public string Wrapped = string.Empty;

    public TimeSpan Deadline;

    public bool Editing;
    public bool Changed;

    /// <summary>
    /// The voice was heard by everyone else, so the victim has to hear it along with the words.
    /// </summary>
    public bool Voiced;
}

[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(MemeSystem))]
public sealed partial class MemeOfferComponent : Component
{
    [ViewVariables]
    public EntityUid Meme;

    [ViewVariables]
    public MemeGift Gift;

    [ViewVariables]
    public float Cost;

    [ViewVariables]
    public bool Deepens;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan End;

    public MemeOfferEui? Eui;
}

[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(MemeSystem))]
public sealed partial class MemeHealingComponent : Component
{
    [ViewVariables]
    public float PerSecond;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan End;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHeal;
}
