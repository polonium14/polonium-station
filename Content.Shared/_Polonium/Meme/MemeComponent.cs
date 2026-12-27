using Content.Shared.Alert;
using Content.Shared.Dataset;
using Content.Shared.EntityEffects;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Meme;

/// <summary>
/// A memetic anomaly: a thought without a body that sits in someone's head and spreads through words.
/// It slips phrases overheard elsewhere into what people around its host say, and only the chosen listener hears them.
/// A listener who has heard enough of them can be moved into. The people it leaves behind keep a trace of it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(SharedMemeSystem))]
public sealed partial class MemeComponent : Component
{
    public override bool SendOnlyToOwner => true;

    #region Attention

    /// <summary>
    /// What every ability is paid with. The anomaly has it as long as people carry it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Attention = 40f;

    [DataField]
    public float MaxAttention = 150f;

    /// <summary>
    /// Attention per minute from the current host.
    /// </summary>
    [DataField]
    public float HostIncome = 10f;

    /// <summary>
    /// Attention per minute from everyone with a light trace.
    /// </summary>
    [DataField]
    public float LightIncome = 2f;

    /// <summary>
    /// Attention per minute from everyone with a deep trace.
    /// </summary>
    [DataField]
    public float DeepIncome = 4f;

    [DataField]
    public ProtoId<AlertPrototype> AttentionAlert = "MemeAttention";

    /// <summary>
    /// Shows the anomaly how far the trace in its current host has grown.
    /// </summary>
    [DataField]
    public ProtoId<AlertPrototype> TraceAlert = "MemeTrace";

    #endregion

    #region Overheard phrases

    /// <summary>
    /// How many foreign phrases open someone's mind.
    /// </summary>
    [DataField]
    public int PhrasesToOpen = 3;

    /// <summary>
    /// Shortest phrase worth remembering, in words.
    /// </summary>
    [DataField]
    public int MinWords = 3;

    /// <summary>
    /// How many phrases the anomaly remembers besides the pinned ones.
    /// </summary>
    [DataField]
    public int ArchiveLimit = 30;

    [DataField]
    public int PinLimit = 5;

    /// <summary>
    /// How close to the host both the speaker and the listener have to be.
    /// </summary>
    [DataField]
    public float PhraseRange = 5f;

    /// <summary>
    /// Least time between two foreign phrases, whoever hears them.
    /// </summary>
    [DataField]
    public TimeSpan PhraseInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a phrase waits for someone to speak.
    /// </summary>
    [DataField]
    public TimeSpan OrderTime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long the listener has to stay away from the host to forget it all.
    /// </summary>
    [DataField]
    public TimeSpan ForgetTime = TimeSpan.FromMinutes(6);

    [DataField]
    public float PhraseCost = 5f;

    #endregion

    #region Mishearing

    /// <summary>
    /// How long the anomaly listens in on one speaker to change what its host hears from them.
    /// </summary>
    [DataField]
    public TimeSpan MishearTime = TimeSpan.FromMinutes(1);

    [DataField]
    public TimeSpan MishearInterval = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long a line waits for the anomaly to pick it up before it reaches the listener as it was said.
    /// </summary>
    [DataField]
    public TimeSpan HoldTime = TimeSpan.FromSeconds(4);

    /// <summary>
    /// How long the anomaly can work on a line it has picked up.
    /// </summary>
    [DataField]
    public TimeSpan EditTime = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Least time between two stopped lines on their way to the listener. Sent at once, they could switch places.
    /// </summary>
    [DataField]
    public TimeSpan LineInterval = TimeSpan.FromSeconds(0.3);

    /// <summary>
    /// How many lines can be changed in one go.
    /// </summary>
    [DataField]
    public int MishearLimit = 3;

    [DataField]
    public float MishearCost = 40f;

    /// <summary>
    /// Price of every other line changed in the same go.
    /// </summary>
    [DataField]
    public float NextMishearCost = 20f;

    #endregion

    #region Moving between heads

    [DataField]
    public float TransferCost = 20f;

    /// <summary>
    /// Price of moving into someone who already has a trace.
    /// </summary>
    [DataField]
    public float ReturnCost = 10f;

    /// <summary>
    /// Price of jumping to a deep trace, however far it is.
    /// </summary>
    [DataField]
    public float JumpCost = 30f;

    [DataField]
    public TimeSpan JumpInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// What the abandoned host whispers when the anomaly moves on.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> TransferPhrases;

    /// <summary>
    /// How far away the anomaly can click on people. Without a head it does so also through walls.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float PickRange = 12f;

    /// <summary>
    /// Jobs that can't be the first host.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<JobPrototype>> FirstHostBlacklist = new();

    /// <summary>
    /// How long a new anomaly can fly around before chance picks its first host.
    /// </summary>
    [DataField]
    public TimeSpan FirstChoiceTime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How often a new anomaly is told how to pick its first host.
    /// </summary>
    [DataField]
    public TimeSpan FirstChoiceReminder = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How far from the host someone can be for the anomaly to step over into them.
    /// </summary>
    [DataField]
    public float TransferRange = 2f;

    /// <summary>
    /// How long an anomaly driven out of its host has to pick one of the heads with a deep trace.
    /// </summary>
    [DataField]
    public TimeSpan RefugeTime = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How long the anomaly stays with a host whose player has left the game.
    /// </summary>
    [DataField]
    public TimeSpan HostAbsenceTime = TimeSpan.FromMinutes(2);

    #endregion

    #region Traces

    /// <summary>
    /// How far a trace has to grow to stay after the anomaly leaves.
    /// </summary>
    [DataField]
    public float LightThreshold = 40f;

    [DataField]
    public float DeepThreshold = 100f;

    /// <summary>
    /// How much the anomaly deepens the trace by itself, without asking the host.
    /// </summary>
    [DataField]
    public float RootGrowth = 10f;

    /// <summary>
    /// How much the trace grows when the host answers the voice, at most once per <see cref="ReplyInterval"/>.
    /// </summary>
    [DataField]
    public float ReplyGrowth = 4f;

    [DataField]
    public TimeSpan ReplyInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How soon after the voice a whisper of the host passes for an answer. Long enough to walk somewhere quiet.
    /// </summary>
    [DataField]
    public TimeSpan WhisperReplyTime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How soon after the voice something said out loud passes for an answer. Later the host just talks to people.
    /// </summary>
    [DataField]
    public TimeSpan AloudReplyTime = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How much the trace grows when the host takes a gift, at most once per <see cref="GiftInterval"/>.
    /// </summary>
    [DataField]
    public float GiftGrowth = 15f;

    [DataField]
    public TimeSpan GiftInterval = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Mind role of someone with a deep trace.
    /// </summary>
    [DataField]
    public EntProtoId DeepTraceRole = "MindRoleMemeAgent";

    #endregion

    #region Gifts

    /// <summary>
    /// How long someone has to accept a gift.
    /// </summary>
    [DataField]
    public TimeSpan OfferTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long someone who turned a gift down is left in peace.
    /// </summary>
    [DataField]
    public TimeSpan RefusalTime = TimeSpan.FromMinutes(1);

    [DataField]
    public float HealAmount = 30f;

    [DataField]
    public TimeSpan HealTime = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan PainlessTime = TimeSpan.FromMinutes(1);

    #endregion

    #region Punishments

    [DataField]
    public TimeSpan SpasmTime = TimeSpan.FromSeconds(10);

    [DataField]
    public float SpasmPain = 45f;

    [DataField]
    public float SpasmSpeed = 0.6f;

    [DataField]
    public float SpasmDropChance = 0.5f;

    [DataField]
    public TimeSpan StuporTime = TimeSpan.FromSeconds(10);

    #endregion

    #region Taking over the body

    [DataField]
    public TimeSpan ControlTime = TimeSpan.FromSeconds(40);

    /// <summary>
    /// Damage that throws the anomaly out of the body's controls.
    /// </summary>
    [DataField]
    public float ControlBreakDamage = 25f;

    /// <summary>
    /// How much every push of the host shortens the takeover.
    /// </summary>
    [DataField]
    public TimeSpan ResistTime = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan ResistTwitchTime = TimeSpan.FromSeconds(3);

    [DataField]
    public float ResistDropChance = 0.35f;

    [DataField]
    public EntProtoId CaptivePrototype = "MemeCaptiveMind";

    #endregion

    #region Medicine

    /// <summary>
    /// Units of the medicine in one treatment that remove a light trace.
    /// </summary>
    [DataField]
    public float LightCureDose = 10f;

    [DataField]
    public float DeepCureDose = 20f;

    /// <summary>
    /// Attention burnt by every unit of the medicine in the host. The anomaly is driven out once it has none left.
    /// </summary>
    [DataField]
    public float BurnPerUnit = 3f;

    /// <summary>
    /// Units it takes to drive the anomaly out even if it has already spent everything.
    /// </summary>
    [DataField]
    public float ExpelDose = 10f;

    #endregion

    #region Goals

    /// <summary>
    /// Goals given once the anomaly has its first host, in this order.
    /// </summary>
    [DataField]
    public List<EntProtoId> Objectives = new();

    /// <summary>
    /// Given as many times as <see cref="KillsByPlayers"/> says, after <see cref="Objectives"/>.
    /// </summary>
    [DataField]
    public EntProtoId? KillObjective;

    /// <summary>
    /// Kill targets from a number of players up.
    /// </summary>
    [DataField]
    public SortedDictionary<int, int> KillsByPlayers = new();

    /// <summary>
    /// One of these is given last.
    /// </summary>
    [DataField]
    public List<EntProtoId> StealObjectives = new();

    [DataField]
    public bool ObjectivesGiven;

    #endregion

    #region End

    /// <summary>
    /// How long everyone touched by a dying anomaly lies stunned.
    /// </summary>
    [DataField]
    public TimeSpan DeathStunTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the player of the anomaly can be away before the role goes to someone else.
    /// </summary>
    [DataField]
    public TimeSpan PlayerAbsenceTime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long the role waits for a ghost before the anomaly dies.
    /// </summary>
    [DataField]
    public TimeSpan AbandonedTime = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Added while the role is offered to ghosts.
    /// </summary>
    [DataField]
    public ComponentRegistry AbandonedComponents = new();

    #endregion

    #region Sounds

    /// <summary>
    /// Heard by the host when the trace in them becomes deep.
    /// </summary>
    [DataField]
    public SoundSpecifier? DeepSound;

    /// <summary>
    /// Light static under everything the anomaly says in a head, heard by both of them.
    /// </summary>
    [DataField]
    public SoundSpecifier? VoiceSound;

    #endregion

    #region State

    [ViewVariables, AutoNetworkedField]
    public EntityUid? Host;

    [ViewVariables, AutoNetworkedField]
    public MemeDepth HostDepth;

    [ViewVariables, AutoNetworkedField]
    public float HostGrowth;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan HostNextReply;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan HostNextGift;

    [ViewVariables, AutoNetworkedField]
    public bool Silenced;

    /// <summary>
    /// Its host's brain was taken out. It can only talk until the brain is in a living body again.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool Trapped;

    [ViewVariables]
    public bool Controlling;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ControlEnd;

    [ViewVariables]
    public bool BorrowMouth;

    [ViewVariables]
    public EntityUid? Mind;

    /// <summary>
    /// Every mind that has played the anomaly. They all share its goals.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Minds = new();

    [ViewVariables]
    public List<MemeMemory> Archive = new();

    [ViewVariables]
    public int? PickedMemory;

    [ViewVariables]
    public EntityUid? PickedSpeaker;

    [ViewVariables]
    public MemeOrder? Order;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPhrase;

    [ViewVariables]
    public EntityUid? MishearAction;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextMishear;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextJump;

    /// <summary>
    /// Heads the anomaly can pick from right now, for free.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Choices = new();

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ChoiceEnd;

    [ViewVariables]
    public bool ChoiceAsked;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextChoiceReminder;

    [ViewVariables]
    public bool Expelled;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? AbsentSince;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? AbandonedUntil;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    public int NextMemoryId;

    #endregion
}

public sealed record MemeOrder(int Memory, EntityUid Listener, EntityUid? Speaker, TimeSpan End);

/// <summary>
/// What an ability of the anomaly takes to be used.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MemeActionComponent : Component
{
    [DataField]
    public float Cost;

    /// <summary>
    /// The price is taken once the host agrees, not when the ability is used.
    /// </summary>
    [DataField]
    public bool PaidOnConsent;

    /// <summary>
    /// Only works on a host with a deep trace.
    /// </summary>
    [DataField]
    public bool NeedsDeepTrace;

    /// <summary>
    /// Works even when the host is on the medicine.
    /// </summary>
    [DataField]
    public bool WorksSilenced;
}

/// <summary>
/// Reagent effect that treats people touched by an anomaly. It drives the anomaly out of them bit by bit.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class TreatMeme : EntityEffectBase<TreatMeme>
{
    /// <summary>
    /// Units of the reagent used up in one metabolism step.
    /// </summary>
    [DataField(required: true)]
    public float Dose;
}
