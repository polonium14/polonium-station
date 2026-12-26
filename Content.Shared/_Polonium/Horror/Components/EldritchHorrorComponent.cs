using Content.Shared.Alert;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// A parasite that crawls into heads and breeds there.
/// The infestation, the chemicals and the eggs follow the cortical borer from Monolith Station (MPL-2.0).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class EldritchHorrorComponent : Component
{
    [DataField]
    public EntityUid? Host;

    [DataField]
    public bool Controlling;

    [DataField, AutoNetworkedField]
    public bool Hiding;

    [DataField]
    public List<EntProtoId> Abilities = new();

    [ViewVariables]
    public List<EntityUid> ActionEntities = new();

    /// <summary>
    /// What the horror has only inside a host.
    /// </summary>
    [DataField]
    public ComponentRegistry HostComponents = new();

    [DataField]
    public Solution DeathPuddle = new();

    [DataField]
    public SoundSpecifier? DeathSound;

    [DataField]
    public SoundSpecifier? HurtSound;

    [DataField]
    public TimeSpan HurtCooldown = TimeSpan.FromSeconds(1.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHurt;

    [DataField]
    public SoundSpecifier? BurrowSound;

    #region Chemicals

    [DataField, AutoNetworkedField]
    public int Chemicals = 50;

    [DataField]
    public int MaxChemicals = 250;

    /// <summary>
    /// Chemicals gained every <see cref="RegenInterval"/> inside a host.
    /// </summary>
    [DataField]
    public int ChemicalRegen = 2;

    /// <summary>
    /// Damage healed every <see cref="RegenInterval"/> inside a host.
    /// </summary>
    [DataField]
    public FixedPoint2 HostHealing = 0.2;

    [DataField]
    public TimeSpan RegenInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRegen;

    [DataField]
    public ProtoId<AlertPrototype> ChemicalAlert = "PoloniumHorrorChemicals";

    #endregion

    #region Getting in and out

    /// <summary>
    /// Time to crawl into the head of someone within reach, or to get ready to leap at someone further away.
    /// </summary>
    [DataField]
    public TimeSpan InfestTime = TimeSpan.FromSeconds(1.2);

    /// <summary>
    /// How far away the target can be when the horror leaps. The range of the action has to match it.
    /// </summary>
    [DataField]
    public float LeapRange = 5f;

    [DataField]
    public float LeapSpeed = 6.5f;

    [DataField]
    public TimeSpan MinLeapTime = TimeSpan.FromSeconds(0.3);

    /// <summary>
    /// How close to the target a leap has to end to count as a hit.
    /// </summary>
    [DataField]
    public float LeapTolerance = 0.8f;

    [ViewVariables, AutoNetworkedField]
    public bool Coiled;

    [ViewVariables, AutoNetworkedField]
    public bool Leaping;

    [ViewVariables]
    public EntityUid? LeapTarget;

    [DataField]
    public TimeSpan LeaveTime = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Time to crawl out of a dying host, before the horror dies with it.
    /// </summary>
    [DataField]
    public TimeSpan EscapeTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the horror lies stunned after it was pulled out of a head.
    /// </summary>
    [DataField]
    public TimeSpan ExtractionStun = TimeSpan.FromSeconds(7);

    /// <summary>
    /// Damage a horror takes when its host dies around it.
    /// </summary>
    [DataField]
    public DamageSpecifier HostDeathDamage = new();

    [DataField]
    public TimeSpan SugarLeaveTime = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Speed multiplier while it lies low.
    /// </summary>
    [DataField]
    public float HidingSpeed = 0.6f;

    /// <summary>
    /// Speed multiplier under a closed door.
    /// </summary>
    [DataField]
    public float DoorSpeed = 0.08f;

    /// <summary>
    /// Friction multiplier under a closed door, so that it can't slide through on its momentum.
    /// </summary>
    [DataField]
    public float DoorFriction = 8f;

    [DataField, AutoNetworkedField]
    public bool UnderDoor;

    #endregion

    #region On a face

    [DataField, AutoNetworkedField]
    public EntityUid? Face;

    [ViewVariables]
    public EntityUid? FaceTarget;

    [DataField]
    public TimeSpan FaceTime = TimeSpan.FromSeconds(6);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan FaceEnd;

    [DataField]
    public TimeSpan TearOffTime = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Strength of the blur left in the eyes, up to 6.
    /// </summary>
    [DataField]
    public float FaceBlur = 4f;

    [DataField]
    public TimeSpan FaceBlurTime = TimeSpan.FromSeconds(3);

    #endregion

    #region Control

    [DataField]
    public TimeSpan ControlTime = TimeSpan.FromSeconds(40);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ControlEnd;

    /// <summary>
    /// Damage to the taken body that hands it back.
    /// </summary>
    [DataField]
    public FixedPoint2 ControlBreakDamage = 25;

    /// <summary>
    /// How long the owner of the body has to resist to get it back, picked at random between the two.
    /// </summary>
    [DataField]
    public TimeSpan ResistMin = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan ResistMax = TimeSpan.FromSeconds(20);

    [ViewVariables]
    public bool Resisted;

    [DataField]
    public EntProtoId CaptiveMindPrototype = "PoloniumHorrorCaptiveMind";

    #endregion

    #region Eggs

    [DataField]
    public EntProtoId EggPrototype = "HorrorEgg";

    [DataField]
    public int EggCost = 200;

    [DataField]
    public TimeSpan LayTime = TimeSpan.FromSeconds(12);

    /// <summary>
    /// Living horrors and eggs there can be at once. Nobody can lay another egg above it.
    /// </summary>
    [DataField]
    public int BroodLimit = 3;

    /// <summary>
    /// Share of the brain's integrity an egg takes from its host.
    /// </summary>
    [DataField]
    public float EggBrainDamage = 0.75f;

    /// <summary>
    /// How long the host is too weak to hit anything, shoot or throw after bringing up an egg.
    /// </summary>
    [DataField]
    public TimeSpan EggWeakness = TimeSpan.FromSeconds(90);

    #endregion
}
