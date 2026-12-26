using Content.Shared.Dataset;
using Content.Shared.Radio;
using Content.Shared.Random;
using Content.Shared.RoundEnd;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// The game rule of a Syndicate infiltration team: its shared objectives, uplink, base and cruiser.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(InfiltratorRuleSystem), typeof(InfiltratorCaptiveSystem), typeof(InfiltratorShuttleSystem))]
public sealed partial class InfiltratorRuleComponent : Component
{
    #region Objectives

    /// <summary>
    /// Major objectives, every one is given at most once. The ones that make no sense this round are skipped.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> MajorObjectives = new();

    [DataField]
    public int MinMajorObjectives = 1;

    [DataField]
    public int MaxMajorObjectives = 2;

    [DataField]
    public int MinMinorObjectives = 3;

    [DataField]
    public int MaxMinorObjectives = 4;

    /// <summary>
    /// Chance for a minor objective to be a theft.
    /// </summary>
    [DataField]
    public float StealChance = 0.5f;

    /// <summary>
    /// Chance for a minor objective that is not a theft to be an assassination. Otherwise it is marooning.
    /// </summary>
    [DataField]
    public float AssassinateChance = 0.7f;

    /// <summary>
    /// Theft objectives and their weights.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<WeightedRandomPrototype> StealObjectives;

    [DataField(required: true)]
    public EntProtoId AssassinateObjective;

    [DataField(required: true)]
    public EntProtoId MaroonObjective;

    /// <summary>
    /// How long after the first infiltrator shows up the objectives are given out.
    /// At the start of a round the crew has to spawn first, they are the targets.
    /// </summary>
    [DataField]
    public TimeSpan ObjectivesDelay = TimeSpan.FromSeconds(30);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? ObjectivesAt;

    /// <summary>
    /// The objectives of the team. All the members share the same entities.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Objectives = new();

    #endregion

    #region Equipment

    [DataField]
    public EntProtoId Implant = "InfiltratorImplant";

    /// <summary>
    /// The store all the implants of the team open.
    /// </summary>
    [DataField]
    public EntProtoId StorePrototype = "InfiltratorUplinkStore";

    [ViewVariables]
    public EntityUid? Store;

    /// <summary>
    /// How many telecrystals every infiltrator adds to the shared uplink.
    /// </summary>
    [DataField]
    public int TelecrystalsPerAgent = 20;

    #endregion

    #region Base and shuttle

    [ViewVariables]
    public EntityUid? BaseMap;

    [ViewVariables]
    public EntityUid? BaseGrid;

    [ViewVariables]
    public EntityUid? Shuttle;

    /// <summary>
    /// How far from the edge of the station the cruiser arrives when it is called.
    /// </summary>
    [DataField]
    public float MinArrivalDistance = 30f;

    [DataField]
    public float MaxArrivalDistance = 60f;

    /// <summary>
    /// The team was seen away from its base, so coming back can end the mission.
    /// </summary>
    [ViewVariables]
    public bool Departed;

    [DataField]
    public ProtoId<RadioChannelPrototype> Channel = "Syndicate";

    #endregion

    #region Captives

    /// <summary>
    /// How long the kidnapped person has to stay alive with the team. After the same time any other outsider
    /// who ended up in the base or on the cruiser in space is sent back to the station.
    /// </summary>
    [DataField]
    public TimeSpan CaptiveTime = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long after the death of the team or the end of the mission its captives are sent back.
    /// </summary>
    [DataField]
    public TimeSpan AbandonedCaptiveTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Outsiders who are in the base or on the cruiser.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, InfiltratorCaptive> Captives = new();

    /// <summary>
    /// The team is dead or done, so nobody guards the captives anymore.
    /// </summary>
    [ViewVariables]
    public bool Abandoned;

    #endregion

    #region Mission end

    /// <summary>
    /// The mission is over, its result will not change except for the marooned targets.
    /// </summary>
    [ViewVariables]
    public bool Finished;

    /// <summary>
    /// What happens to the round when the team finishes its mission.
    /// </summary>
    [DataField]
    public RoundEndBehavior RoundEndBehavior = RoundEndBehavior.Nothing;

    [DataField]
    public TimeSpan EvacShuttleTime = TimeSpan.FromMinutes(5);

    [DataField]
    public string RoundEndTextSender = "comms-console-announcement-title-centcom";

    [DataField]
    public string RoundEndTextShuttleCall = "infiltrator-round-end-shuttle-called";

    [DataField]
    public string RoundEndTextAnnouncement = "infiltrator-round-end-shuttle-already-called";

    /// <summary>
    /// What the Syndicate has to say about every result.
    /// </summary>
    [DataField]
    public Dictionary<InfiltratorResult, ProtoId<LocalizedDatasetPrototype>> Comments = new();

    [DataField]
    public SoundSpecifier BriefingSound = new SoundPathSpecifier("/Audio/Ambience/Antag/traitor_start.ogg");

    #endregion

    /// <summary>
    /// How often the state of the mission is checked.
    /// </summary>
    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}

public sealed class InfiltratorCaptive
{
    /// <summary>
    /// How long they have been with the team.
    /// </summary>
    public TimeSpan Held;

    /// <summary>
    /// How long they have been with the team without dying.
    /// </summary>
    public TimeSpan HeldAlive;

    /// <summary>
    /// How long they have been there since nobody guards them. Only counted for the ones the team left behind,
    /// not for the crew who came to see the base later.
    /// </summary>
    public TimeSpan? HeldAbandoned;

    /// <summary>
    /// They were the target of a finished kidnapping, so there is no reason to hold them any longer.
    /// </summary>
    public bool Questioned;
}

public enum InfiltratorResult : byte
{
    AllDead,
    NoneComplete,
    SomeComplete,
    MostComplete,
    AllComplete,
}
