using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Voidwalker.Components;

/// <summary>
/// A creature of glass that hides in space, walks through windows and takes people away to the void.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class VoidwalkerComponent : Component
{
    /// <summary>
    /// The walker is under the station: nobody sees it, nothing stops it and nothing hurts it.
    /// </summary>
    [ViewVariables, AutoNetworkedField, Access(typeof(SharedVoidwalkerSystem))]
    public bool Diving;

    [DataField]
    public List<EntProtoId> Actions = new();

    [DataField]
    public EntProtoId DiveAction = "ActionVoidwalkerDive";

    [ViewVariables]
    public EntityUid? DiveActionEntity;

    [DataField]
    public EntProtoId ConvertAction = "ActionVoidwalkerConvert";

    [ViewVariables]
    public EntityUid? ConvertActionEntity;

    #region Glass

    /// <summary>
    /// How far around the walker grilles are checked for power, in tiles.
    /// </summary>
    [DataField]
    public float GrilleCheckRange = 2.5f;

    [DataField]
    public TimeSpan GrilleCheckInterval = TimeSpan.FromSeconds(0.25);

    [ViewVariables, AutoPausedField]
    public TimeSpan NextGrilleCheck;

    /// <summary>
    /// How long the glass stays soft for everybody else after the walker went through it.
    /// </summary>
    [DataField]
    public TimeSpan SoftGlassTime = TimeSpan.FromSeconds(5);

    [ViewVariables, AutoPausedField]
    public TimeSpan NextShockPopup;

    [ViewVariables]
    public EntityUid? LastGrid;

    [ViewVariables]
    public Vector2i LastTile;

    #endregion

    #region Camouflage

    /// <summary>
    /// The player's own switch. Off means the walker stays visible in space.
    /// </summary>
    [ViewVariables]
    public bool CamouflageOn = true;

    /// <summary>
    /// How long an attack or a wound shows the walker.
    /// </summary>
    [DataField]
    public TimeSpan RevealTime = TimeSpan.FromSeconds(5);

    [ViewVariables, AutoPausedField]
    public TimeSpan RevealedUntil;

    #endregion

    #region Dive

    /// <summary>
    /// How long it takes to sink from open space.
    /// </summary>
    [DataField]
    public TimeSpan DiveTime = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How long it takes to sink into a nebula, which also uses it up.
    /// </summary>
    [DataField]
    public TimeSpan NebulaDiveTime = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan SurfaceTime = TimeSpan.FromSeconds(1);

    [DataField]
    public float DiveSpeedModifier = 1.7f;

    [DataField]
    public SoundSpecifier? DiveSound;

    /// <summary>
    /// The nebula the walker jumped to last, to go on from it.
    /// </summary>
    [ViewVariables]
    public EntityUid? LastNebula;

    #endregion

    #region Abilities

    [DataField]
    public TimeSpan UnsettleTime = TimeSpan.FromSeconds(6);

    [DataField]
    public float UnsettleRange = 9f;

    [DataField]
    public TimeSpan UnsettleParalyzeTime = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan UnsettleSlurTime = TimeSpan.FromSeconds(20);

    [DataField]
    public float UnsettleStamina = 80f;

    [DataField]
    public float DashSpeed = 18f;

    /// <summary>
    /// What a dash does to the person it runs into.
    /// </summary>
    [DataField]
    public DamageSpecifier DashDamage = new();

    [DataField]
    public TimeSpan DashKnockdownTime = TimeSpan.FromSeconds(1);

    [DataField]
    public int MaxTelepathyLength = 200;

    [DataField]
    public TimeSpan ConvertTime = TimeSpan.FromSeconds(8);

    /// <summary>
    /// What is left of the wall, in the order it is put there.
    /// </summary>
    [DataField]
    public List<EntProtoId> ConvertedWall = new();

    #endregion

    #region Attacks

    /// <summary>
    /// Added to a light attack on somebody who breathes: it takes the air away instead of bruising.
    /// </summary>
    [DataField]
    public DamageSpecifier SuffocatingHit = new();

    /// <summary>
    /// How long an attack stuns somebody who is already helpless. It does not hurt them.
    /// </summary>
    [DataField]
    public TimeSpan HelplessStunTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long an attack puts to sleep somebody the void already knows. It does not hurt them.
    /// </summary>
    [DataField]
    public TimeSpan VoidedSleepTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the touch of the walker keeps a helpless person from dying.
    /// </summary>
    [DataField]
    public TimeSpan GraspTime = TimeSpan.FromSeconds(15);

    #endregion

    #region Kidnapping

    [DataField]
    public TimeSpan KidnapTime = TimeSpan.FromSeconds(6);

    /// <summary>
    /// How much of the damage that knocks a person out is left after they are taken.
    /// </summary>
    [DataField]
    public float KidnapDamageLeft = 0.1f;

    [DataField]
    public SoundSpecifier? KidnapSound;

    /// <summary>
    /// Wall conversions earned with every kidnapped person.
    /// </summary>
    [DataField]
    public int ConversionsPerKidnap = 1;

    #endregion

    #region Body

    /// <summary>
    /// What open space heals every <see cref="HealInterval"/>.
    /// </summary>
    [DataField]
    public DamageSpecifier SpaceHealing = new();

    [DataField]
    public TimeSpan HealInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHeal;

    [DataField]
    public ProtoId<DamageGroupPrototype> ChippingDamageGroup = "Brute";

    /// <summary>
    /// A hit at least this strong knocks a shard off.
    /// </summary>
    [DataField]
    public FixedPoint2 ChippingDamage = 20;

    [DataField]
    public EntityTableSelector? ChippedShards;

    [DataField]
    public EntityTableSelector? Remains;

    [DataField]
    public SoundSpecifier? ShatterSound;

    #endregion
}
