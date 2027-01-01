using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Xenobiology;

[Serializable, NetSerializable]
public enum XenoSlimeStage : byte
{
    Baby,
    Adult,
    Old,
    Elder,
}

/// <summary>
/// A slime that feeds on living creatures, grows up and splits into new slimes.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class XenoSlimeComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<SlimeBreedPrototype> Breed = "Grey";

    [DataField, AutoNetworkedField]
    public XenoSlimeStage Stage = XenoSlimeStage.Baby;

    #region Breeding

    /// <summary>
    /// What an adult splits into.
    /// </summary>
    [DataField]
    public EntProtoId OffspringPrototype = "MobXenoSlime";

    /// <summary>
    /// Taken from the breed unless the slime inherits it from its parent.
    /// </summary>
    [DataField]
    public float MutationChance;

    /// <inheritdoc cref="MutationChance"/>
    [DataField]
    public int MaxOffspring;

    /// <summary>
    /// Offspring that the slime has on top of the usual number, because of its age.
    /// </summary>
    [ViewVariables]
    public int BonusOffspring;

    /// <summary>
    /// The breed of all the offspring but the <see cref="PerfectMutation"/>, set once a <see cref="SlimeSpecialMutation"/>
    /// has been triggered.
    /// </summary>
    [ViewVariables]
    public ProtoId<SlimeBreedPrototype>? SpecialMutation;

    /// <summary>
    /// Heat damage taken since the last update.
    /// </summary>
    [ViewVariables]
    public float RecentHeat;

    /// <summary>
    /// Heat damage taken between the last two updates.
    /// </summary>
    [ViewVariables]
    public float PreviousHeat;

    /// <summary>
    /// How large the slime is drawn at the later stages of its life.
    /// </summary>
    [DataField]
    public Dictionary<XenoSlimeStage, float> StageScale = new();

    /// <summary>
    /// The breed that one of the offspring is sure to be once the mutation chance reaches 100%.
    /// </summary>
    [DataField]
    public ProtoId<SlimeBreedPrototype>? PerfectMutation = "Rainbow";

    /// <summary>
    /// How many extracts a grinder gets out of the slime.
    /// </summary>
    [DataField]
    public int Extracts = 1;

    /// <summary>
    /// The most extracts that steroid potions can bring a slime to.
    /// </summary>
    [DataField]
    public int MaxExtracts = 5;

    /// <summary>
    /// The hunger value at which a baby grows up, and what growing up takes away.
    /// </summary>
    [DataField]
    public float GrowthHunger = 95f;

    /// <inheritdoc cref="GrowthHunger"/>
    [DataField]
    public float GrowthCost = 50f;

    /// <summary>
    /// The hunger value at which an adult splits.
    /// </summary>
    [DataField]
    public float SplitHunger = 125f;

    /// <summary>
    /// An adult this close to splitting starts to shake.
    /// </summary>
    [DataField]
    public float ShakeMargin = 25f;

    /// <summary>
    /// The hunger of a slime that is stored in something. It stays the same until the slime gets out.
    /// </summary>
    [ViewVariables]
    public float? HeldHunger;

    /// <summary>
    /// The least <see cref="HeldHunger"/>, high enough for a stored slime not to starve.
    /// </summary>
    [DataField]
    public float MinHeldHunger = 15f;

    /// <summary>
    /// The last name the slime got from its breed. A slime with any other name keeps it.
    /// </summary>
    [ViewVariables]
    public string? BreedName;

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    [DataField]
    public SoundSpecifier SplitSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");

    #endregion

    #region Feeding

    /// <summary>
    /// The creature the slime is feeding on.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Victim;

    [DataField]
    public TimeSpan LatchDelay = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan FeedInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The damage dealt every <see cref="FeedInterval"/>. The slime gains as much hunger as it deals.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier FeedDamage = new();

    /// <summary>
    /// Blood drunk every <see cref="FeedInterval"/>.
    /// </summary>
    [DataField]
    public float FeedBlood = 2.5f;

    [DataField]
    public ProtoId<ReagentPrototype> ToxinReagent = "XenoSlimeToxin";

    [DataField]
    public float ToxinAmount = 0.15f;

    /// <summary>
    /// A slime with less hunger than this hunts people, not only animals.
    /// </summary>
    [DataField]
    public float HuntPeopleHunger = 60f;

    /// <summary>
    /// How long a slime torn off its victim stays stunned.
    /// </summary>
    [DataField]
    public TimeSpan TornOffStun = TimeSpan.FromSeconds(3);

    [DataField]
    public SoundSpecifier FeedSound = new SoundPathSpecifier("/Audio/Voice/Talk/slime.ogg");

    #endregion

    #region Friendship

    /// <summary>
    /// The one who won the slime over by petting it.
    /// </summary>
    [ViewVariables]
    public EntityUid? Tamer;

    /// <summary>
    /// A docile slime does not feed, fight or split.
    /// </summary>
    [DataField]
    public bool Docile;

    /// <summary>
    /// Those the slime neither eats nor fears: its tamer and whoever watched it or its parent split.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Friends = new();

    /// <summary>
    /// From 0 to 1. Grows with every animal eaten.
    /// </summary>
    [DataField]
    public float Friendship;

    [DataField]
    public float FriendshipPerMeal = 0.1f;

    [DataField]
    public float FriendshipToCommand = 0.15f;

    /// <summary>
    /// What an order that the slime will not listen to costs.
    /// </summary>
    [DataField]
    public float FriendshipLoss = 0.1f;

    /// <summary>
    /// Whoever can be seen this close when a slime splits becomes a friend of its offspring.
    /// </summary>
    [DataField]
    public float FriendRange = 6f;

    [DataField]
    public EntProtoId TameEffect = "EffectHearts";

    [ViewVariables]
    public EntityUid? Following;

    /// <summary>
    /// How long a slime told to stop stays put.
    /// </summary>
    [DataField]
    public TimeSpan StopDuration = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Until when the slime obeys an order to stop.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? StoppedUntil;

    #endregion

    #region Fighting

    /// <summary>
    /// The one the slime is chasing, because it was hurt or ordered to.
    /// </summary>
    [ViewVariables]
    public EntityUid? Enemy;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EnemyUntil;

    /// <summary>
    /// How long a slime ordered to attack keeps at it.
    /// </summary>
    [DataField]
    public TimeSpan OrderedAttackDuration = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan RetaliateDuration = TimeSpan.FromSeconds(8);

    [DataField]
    public float RetaliateRange = 15f;

    [DataField]
    public float ChaseSpeed = 1.3f;

    [DataField]
    public float KnockdownChance = 0.15f;

    [DataField]
    public TimeSpan KnockdownDuration = TimeSpan.FromSeconds(3);

    #endregion
}
