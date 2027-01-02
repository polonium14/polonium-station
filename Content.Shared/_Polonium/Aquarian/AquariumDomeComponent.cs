using System.Numerics;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Tools;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Aquarian;

/// <summary>
/// The fish of an aquarian and the glass dome it swims in. This is the brain organ of the chassis: the mind goes with it.
/// A shattered dome leaves the same entity as a bare fish, so nobody loses their character when the glass breaks.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class AquariumDomeComponent : Component
{
    /// <summary>
    /// Whether the fish is inside its own glass dome. Without it this is a bare fish.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool HasDome = true;

    /// <summary>
    /// How much water there is around the fish, in the dome or in the vessel that holds it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public AquariumWaterLevel WaterLevel = AquariumWaterLevel.Full;

    /// <summary>
    /// Whether the fish has died.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool FishDead;

    /// <summary>
    /// Whether the fish has already been cut up. The remains can be brought back to life, but give no more food.
    /// </summary>
    [DataField]
    public bool Sliced;

    /// <summary>
    /// Suffocation and poison of the fish while it is not mounted on a chassis. A chassis carries them as its own damage.
    /// </summary>
    [DataField]
    public DamageSpecifier FishDamage = new();

    /// <summary>
    /// Name of the character, kept while the dome is off the chassis.
    /// </summary>
    [DataField]
    public string? StoredName;

    /// <summary>
    /// The reagent the fish breathes.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype> WaterReagent = "Water";

    /// <summary>
    /// Water a restored dome is filled with.
    /// </summary>
    [DataField]
    public float FullWater = 100f;

    /// <summary>
    /// How much liquid the dome holds. A little more than its water, so food and medicine still fit in.
    /// </summary>
    [DataField]
    public float DomeVolume = 120f;

    /// <summary>
    /// Below this much water the fish slowly suffocates.
    /// </summary>
    [DataField]
    public float LowWater = 30f;

    /// <summary>
    /// Below this much water the dome counts as empty.
    /// </summary>
    [DataField]
    public float EmptyWater = 1f;

    /// <summary>
    /// How often the water and the fish are updated.
    /// </summary>
    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// When the water and the fish are updated next.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    /// <summary>
    /// Suffocation per update without water, or in boiling water.
    /// </summary>
    [DataField]
    public float SuffocationEmpty = 8f;

    /// <summary>
    /// Suffocation per update in too little water, or in water that is freezing or too hot.
    /// </summary>
    [DataField]
    public float SuffocationLow = 2f;

    /// <summary>
    /// Suffocation that passes per update in good water.
    /// </summary>
    [DataField]
    public float SuffocationRecovery = 4f;

    /// <summary>
    /// Suffocation that kills a fish outside of a chassis.
    /// </summary>
    [DataField]
    public float LethalSuffocation = 200f;

    /// <summary>
    /// A fish that has suffocated at least this much when its chassis dies, dies with it.
    /// </summary>
    [DataField]
    public float ChassisDeathSuffocation = 150f;

    /// <summary>
    /// Water temperatures in kelvins: below the first it freezes, below the second it slows the fish down.
    /// </summary>
    [DataField]
    public float FreezingTemperature = 273.15f;

    /// <inheritdoc cref="FreezingTemperature"/>
    [DataField]
    public float ColdTemperature = 283.15f;

    /// <summary>
    /// Water temperatures in kelvins: from the first it evaporates and scalds the fish, from the second it boils.
    /// </summary>
    [DataField]
    public float HotTemperature = 318.15f;

    /// <inheritdoc cref="HotTemperature"/>
    [DataField]
    public float BoilingTemperature = 373.15f;

    /// <summary>
    /// Share of the difference to the temperature around the dome that the water takes on per update.
    /// </summary>
    [DataField]
    public float TemperatureExchange = 0.25f;

    /// <summary>
    /// Water lost per update in hot water.
    /// </summary>
    [DataField]
    public float HotEvaporation = 0.5f;

    /// <summary>
    /// Water lost per update in boiling water.
    /// </summary>
    [DataField]
    public float BoilingEvaporation = 3f;

    /// <summary>
    /// Speed of the chassis with cold and with freezing water.
    /// </summary>
    [DataField]
    public float ColdSpeed = 0.8f;

    /// <inheritdoc cref="ColdSpeed"/>
    [DataField]
    public float FreezingSpeed = 0.5f;

    /// <summary>
    /// Damage a dome off its chassis takes before it shatters.
    /// </summary>
    [DataField]
    public float DomeIntegrity = 30f;

    /// <summary>
    /// Damage that kills a bare fish.
    /// </summary>
    [DataField]
    public float FishIntegrity = 5f;

    /// <summary>
    /// Damage a dome takes when it lands after a throw.
    /// </summary>
    [DataField]
    public DamageSpecifier LandDamage = new();

    /// <summary>
    /// What the shattered dome leaves behind.
    /// </summary>
    [DataField]
    public EntProtoId Shard = "ShardGlass";

    /// <summary>
    /// Sound of the dome shattering.
    /// </summary>
    [DataField]
    public SoundSpecifier ShatterSound = new SoundCollectionSpecifier("GlassBreak");

    /// <summary>
    /// Smallest vessel a bare fish fits into.
    /// </summary>
    [DataField]
    public float VesselMinVolume = 50f;

    /// <summary>
    /// Water a vessel needs before a bare fish can be let into it.
    /// </summary>
    [DataField]
    public float VesselMinWater = 10f;

    /// <summary>
    /// Tool that cuts a bare fish up.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> SliceQuality = "Slicing";

    /// <summary>
    /// How long it takes to cut a bare fish up.
    /// </summary>
    [DataField]
    public TimeSpan SliceDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// What a bare fish is cut into.
    /// </summary>
    [DataField]
    public EntProtoId SliceResult = "FoodSushiAquarian";

    /// <summary>
    /// How many pieces a bare fish is cut into.
    /// </summary>
    [DataField]
    public int SliceCount = 2;

    /// <summary>
    /// How long it takes to mount the dome on a chassis.
    /// </summary>
    [DataField]
    public TimeSpan MountDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Where the swimming fish is drawn on the dome while that is lying about as an item.
    /// </summary>
    [DataField]
    public Vector2 ItemFishOffset = new(0f, -0.4375f);

    /// <summary>
    /// The state of the water the player was last told about.
    /// </summary>
    [ViewVariables]
    public AquariumWaterState WaterState = AquariumWaterState.Good;
}

/// <summary>
/// What the water does to the fish, from the point of view of the player.
/// </summary>
[Serializable, NetSerializable]
public enum AquariumWaterState : byte
{
    Good,
    Cold,
    Low,
    Freezing,
    Hot,
    Empty,
}

/// <summary>
/// How much water others can see around the fish.
/// </summary>
[Serializable, NetSerializable]
public enum AquariumWaterLevel : byte
{
    None,
    Low,
    Full,
}

/// <summary>
/// Sprite layers of the dome as an item.
/// </summary>
[Serializable, NetSerializable]
public enum AquariumDomeLayers : byte
{
    Water,
    Fish,
    Glass,
}
