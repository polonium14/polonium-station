using Content.Shared._Polonium.Abductors;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Abductors;

/// <summary>
/// The drive of an abductor ship. Its charge comes from the glands working in the crew of the station and from
/// the results the abductors bring in, and pays for the cloak and for jumps.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AbductorDriveSystem))]
public sealed partial class AbductorDriveComponent : Component
{
    [DataField]
    public float MaxCharge = 100f;

    /// <summary>
    /// The charge the drive has. The prototype value is what the ship arrives with.
    /// </summary>
    [DataField]
    public float Charge = 40f;

    /// <summary>
    /// Whether the ship is hidden from radars.
    /// </summary>
    [DataField]
    public bool Cloaked = true;

    /// <summary>
    /// Charge per minute the cloak takes while the ship is no farther from the station than <see cref="MinJumpDistance"/>.
    /// </summary>
    [DataField]
    public float MinCloakDrain = 3f;

    /// <summary>
    /// Charge per minute the cloak takes while the ship is at <see cref="MaxJumpDistance"/> from the station or beyond.
    /// In between the cost grows evenly with the distance.
    /// </summary>
    [DataField]
    public float MaxCloakDrain = 6f;

    /// <summary>
    /// Charge per minute each living carrier of a woken gland brings in.
    /// </summary>
    [DataField]
    public float CarrierIncome = 1f;

    /// <summary>
    /// Charge for every experiment the chamber records.
    /// </summary>
    [DataField]
    public float ExperimentCharge = 10f;

    /// <summary>
    /// Charge for every hypothesis the Curator confirms.
    /// </summary>
    [DataField]
    public float HypothesisCharge = 10f;

    /// <summary>
    /// Charge one credit of the ship turns into.
    /// </summary>
    [DataField]
    public float ChargePerCredit = 10f;

    [DataField]
    public float JumpCost = 30f;

    [DataField]
    public TimeSpan JumpCooldown = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Seconds the drive spools up before the ship leaves.
    /// </summary>
    [DataField]
    public float JumpStartupTime = 6f;

    /// <summary>
    /// Seconds the ship spends in hyperspace.
    /// </summary>
    [DataField]
    public float JumpTravelTime = 15f;

    /// <summary>
    /// The closest to the edge of the station a jump can end, in tiles.
    /// </summary>
    [DataField]
    public float MinJumpDistance = 36f;

    /// <summary>
    /// The farthest from the edge of the station a jump can end, in tiles.
    /// </summary>
    [DataField]
    public float MaxJumpDistance = 128f;

    /// <summary>
    /// How many random spots the drive tries before it gives up on a jump.
    /// </summary>
    [DataField]
    public int JumpAttempts = 16;

    /// <summary>
    /// Free space the drive wants around the ship where it comes out, in tiles.
    /// </summary>
    [DataField]
    public float JumpClearance = 8f;

    /// <summary>
    /// The Curator warns the crew once when a working cloak leaves this much charge or less.
    /// </summary>
    [DataField]
    public float LowCharge = 10f;

    /// <summary>
    /// How long the ship has to stay visible before the station hears about it.
    /// </summary>
    [DataField]
    public TimeSpan AnnounceDelay = TimeSpan.FromMinutes(2);

    [DataField]
    public LocId Announcement = "abductor-drive-announcement";

    [DataField]
    public Color AnnouncementColor = Color.FromHex("#ff0099");

    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> LowLine = "AbductorCuratorDriveLow";

    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> StarvedLine = "AbductorCuratorDriveStarved";

    /// <summary>
    /// Charge a resonance needs to start. Starting it burns all of the charge, this much or more.
    /// </summary>
    [DataField]
    public float ResonanceCost = 90f;

    [DataField]
    public TimeSpan ResonanceDuration = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Time between the waves of a resonance. In each wave every woken gland on the station acts.
    /// The first wave comes this long after the start.
    /// </summary>
    [DataField]
    public TimeSpan ResonanceInterval = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Spawned on every gland carrier a wave reaches.
    /// </summary>
    [DataField]
    public EntProtoId ResonanceEffect = "EffectAbductorPulse";

    [DataField]
    public LocId ResonanceAnnouncement = "abductor-drive-resonance-announcement";

    [DataField]
    public LocId ResonanceEndAnnouncement = "abductor-drive-resonance-end-announcement";

    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> ResonanceStartedLine = "AbductorCuratorResonanceStarted";

    /// <summary>
    /// What the Curator says when a resonance dies out because no gland carrier is left.
    /// </summary>
    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> ResonanceFadedLine = "AbductorCuratorResonanceFaded";

    /// <summary>
    /// What the Curator says when the console is lost in the middle of a resonance.
    /// </summary>
    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> ResonanceBrokenLine = "AbductorCuratorResonanceBroken";

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextJump;

    /// <summary>
    /// When the station is told about the visible ship, if the cloak does not come back before that.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? AnnounceAt;

    [DataField]
    public bool WarnedLow;

    /// <summary>
    /// When the running resonance ends. Null while there is none.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? ResonanceEnd;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWave;
}
