using Content.Shared.Stacks;
using Content.Shared.Tools;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Aquarian;

/// <summary>
/// The mechanical body of an aquarian. It has no blood and does not breathe, it is repaired with tools, and dents in it
/// let the water out of the <see cref="AquariumDomeComponent"/> mounted on its collar.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class AquarianChassisComponent : Component
{
    /// <summary>
    /// Speed modifier from the temperature of the water.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WaterSpeed = 1f;

    /// <summary>
    /// A chassis that has never had a fish. It starts out switched off and takes the name of the first fish mounted on it.
    /// </summary>
    [DataField]
    public bool Unclaimed;

    /// <summary>
    /// Brute damage to the head from which the dome leaks. Every this much damage lets out one unit per update.
    /// </summary>
    [DataField]
    public float CrackDamage = 15f;

    /// <summary>
    /// Brute damage to the head from which the dome shatters.
    /// </summary>
    [DataField]
    public float ShatterDamage = 60f;

    /// <summary>
    /// Brute damage to the rest of the chassis from which it leaks.
    /// </summary>
    [DataField]
    public float LeakDamage = 20f;

    /// <summary>
    /// Every this much brute damage to the rest of the chassis lets out one unit per update.
    /// </summary>
    [DataField]
    public float LeakDivisor = 40f;

    /// <summary>
    /// Whether the player has been told that water is leaking out.
    /// </summary>
    [ViewVariables]
    public bool Leaking;

    /// <summary>
    /// How long after the death of the chassis a living fish comes off it.
    /// </summary>
    [DataField]
    public TimeSpan EjectDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// When the dome comes off the dead chassis.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? EjectAt;

    /// <summary>
    /// How long an EMP paralyzes the chassis.
    /// </summary>
    [DataField]
    public TimeSpan EmpParalyzeTime = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Time to pour a container into the dome, into someone else's or one's own.
    /// </summary>
    [DataField]
    public TimeSpan PourDelay = TimeSpan.FromSeconds(3);

    /// <inheritdoc cref="PourDelay"/>
    [DataField]
    public TimeSpan SelfPourDelay = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// Time to fill the dome at a sink or a water tank, and to empty it.
    /// </summary>
    [DataField]
    public TimeSpan SinkDelay = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Sound of water poured into or out of the dome.
    /// </summary>
    [DataField]
    public SoundSpecifier PourSound = new SoundPathSpecifier("/Audio/Effects/Fluids/slosh.ogg");

    /// <summary>
    /// Tool that mends brute damage.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> RepairQuality = "Welding";

    /// <summary>
    /// Brute damage mended by one weld.
    /// </summary>
    [DataField]
    public float WeldRepair = 15f;

    /// <summary>
    /// Fuel used by one weld.
    /// </summary>
    [DataField]
    public float WeldFuel = 5f;

    /// <summary>
    /// Wires that mend burn damage.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<StackPrototype>> RepairStacks = ["Cable", "CableMV", "CableHV"];

    /// <summary>
    /// Burn damage mended by one length of wire.
    /// </summary>
    [DataField]
    public float CableRepair = 15f;

    /// <summary>
    /// How long one repair takes.
    /// </summary>
    [DataField]
    public TimeSpan RepairDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How many times longer it takes to repair oneself.
    /// </summary>
    [DataField]
    public float SelfRepairPenalty = 2f;
}

/// <summary>
/// A folded chassis from the exosuit fabricator, unfolded by hand.
/// </summary>
[RegisterComponent]
public sealed partial class AquarianChassisKitComponent : Component
{
    /// <summary>
    /// What it unfolds into.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Chassis;

    /// <summary>
    /// How long unfolding takes.
    /// </summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(5);
}

/// <summary>
/// An empty dome that a bare fish can be moved into, along with the water inside.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AquariumDomeShellComponent : Component
{
    /// <summary>
    /// Solution whose contents go along with the fish.
    /// </summary>
    [DataField]
    public string Solution = "beaker";
}

/// <summary>
/// Put on a container of water while a bare fish lives in it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class AquariumVesselComponent : Component
{
    /// <summary>
    /// Container that holds the fish.
    /// </summary>
    public const string ContainerId = "aquarian_fish";
}
