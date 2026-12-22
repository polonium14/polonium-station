using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Requires doing something with an <see cref="ObjectiveDeviceComponent"/> or a bomb at places picked from station beacons.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveDeviceSystem))]
public sealed partial class PlantDeviceConditionComponent : Component
{
    /// <summary>
    /// One group is picked at random from the ones that exist on the station, then the places are picked from it.
    /// </summary>
    [DataField(required: true)]
    public List<BeaconGroup> Groups = new();

    [DataField]
    public int MinPlaces = 1;

    [DataField]
    public int MaxPlaces = 1;

    /// <summary>
    /// How far from the beacon still counts as the place.
    /// </summary>
    [DataField]
    public float Range = 8f;

    /// <summary>
    /// If true, the device has to stay planted until the end of the round.
    /// </summary>
    [DataField]
    public bool KeepPlanted;

    /// <summary>
    /// Gets "places", "department" and "count".
    /// </summary>
    [DataField(required: true)]
    public LocId Title;

    /// <inheritdoc cref="Title"/>
    [DataField(required: true)]
    public LocId Description;

    /// <summary>
    /// The picked group.
    /// </summary>
    [ViewVariables]
    public BeaconGroup? Group;

    [ViewVariables]
    public List<ObjectivePlace> Places = new();

    /// <summary>
    /// Set when the whole objective is done for good.
    /// </summary>
    [ViewVariables]
    public bool Completed;

    /// <summary>
    /// The device planted at one of the places right now.
    /// </summary>
    [ViewVariables]
    public EntityUid? Planted;
}

/// <summary>
/// Station beacons that belong together, usually a department.
/// </summary>
[DataDefinition]
public sealed partial class BeaconGroup
{
    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public HashSet<EntProtoId> Beacons = new();
}

/// <summary>
/// A target place of an objective.
/// </summary>
public sealed class ObjectivePlace(string name, EntityCoordinates coordinates)
{
    public readonly string Name = name;
    public readonly EntityCoordinates Coordinates = coordinates;
    public bool Done;
}

/// <summary>
/// A device that gets attached to the floor by using it in hand. Anybody can take it off again.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveDeviceSystem))]
public sealed partial class ObjectiveDeviceComponent : Component
{
    [DataField]
    public TimeSpan PlantDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan RemoveDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// If true, it can be planted anywhere and doesn't need an objective.
    /// </summary>
    [DataField]
    public bool AnyPlace;

    /// <summary>
    /// How long it has to stay planted to do its thing. Null if just being there is enough.
    /// </summary>
    [DataField]
    public TimeSpan? WorkTime;

    /// <summary>
    /// How often a working device can be heard. Null for silent ones.
    /// </summary>
    [DataField]
    public TimeSpan? PingInterval;

    [DataField]
    public SoundSpecifier PingSound = new SoundPathSpecifier("/Audio/Machines/beep.ogg", AudioParams.Default.WithVolume(-8f).WithMaxDistance(6f));

    [ViewVariables]
    public bool Planted;
}

/// <summary>
/// Present on planted devices that are counting down.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveDeviceSystem)), AutoGenerateComponentPause]
public sealed partial class WorkingObjectiveDeviceComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPing;
}

/// <summary>
/// A device that marks its place as done, then comes loose so it can be carried to the next one.
/// </summary>
[RegisterComponent]
public sealed partial class MappingScannerComponent : Component;

/// <summary>
/// A device that opens, bolts or electrifies every airlock of the department it was planted in.
/// </summary>
[RegisterComponent]
public sealed partial class DoorVirusComponent : Component;

/// <summary>
/// A bomb that completes <see cref="PlantDeviceConditionComponent"/> by going off at one of its places.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveDeviceSystem))]
public sealed partial class ObjectiveBombComponent : Component
{
    /// <summary>
    /// Trigger key of the explosion.
    /// </summary>
    [DataField]
    public string Key = "timer";
}
