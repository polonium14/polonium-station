using Content.Server.Objectives.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Requires draining power with the sink given for this objective.
/// The number of megajoules comes from <see cref="NumberObjectiveComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(SabotageObjectivesSystem))]
public sealed partial class PowerDrainConditionComponent : Component
{
    /// <summary>
    /// Most energy seen in one of the sinks, in joules.
    /// </summary>
    [ViewVariables]
    public float Drained;
}

/// <summary>
/// Requires damaging the supermatter crystal without destroying it.
/// </summary>
[RegisterComponent, Access(typeof(SabotageObjectivesSystem))]
public sealed partial class SupermatterDamageConditionComponent : Component
{
    /// <summary>
    /// Integrity in percent the crystal has to fall below.
    /// </summary>
    [DataField]
    public float Threshold = 50f;

    [ViewVariables]
    public EntityUid? Crystal;

    /// <summary>
    /// Lowest integrity seen so far.
    /// </summary>
    [ViewVariables]
    public float Lowest = 100f;
}

/// <summary>
/// Requires getting rid of every machine of one type at a few places.
/// Places are checked instead of the machines, so rebuilding them there undoes the sabotage.
/// </summary>
[RegisterComponent, Access(typeof(SabotageObjectivesSystem))]
public sealed partial class DestroyMachinesConditionComponent : Component
{
    /// <summary>
    /// Machine types to pick from, the ones missing on the station are skipped.
    /// </summary>
    [DataField(required: true)]
    public List<MachineTarget> Machines = new();

    [DataField]
    public int MaxPlaces = 4;

    /// <summary>
    /// How far around a place there can't be any machine of the type.
    /// </summary>
    [DataField]
    public float Range = 7f;

    /// <summary>
    /// Gets "machine" and "places".
    /// </summary>
    [DataField(required: true)]
    public LocId Title;

    [ViewVariables]
    public MachineTarget? Machine;

    [ViewVariables]
    public List<EntityCoordinates> Places = new();
}

/// <summary>
/// A type of machine to destroy.
/// </summary>
[DataDefinition]
public sealed partial class MachineTarget
{
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Name of the component every machine of this type has.
    /// </summary>
    [DataField(required: true)]
    public string Component = string.Empty;

    /// <summary>
    /// If not empty, the machine also has to be one of these prototypes.
    /// </summary>
    [DataField]
    public HashSet<EntProtoId> Prototypes = new();
}

/// <summary>
/// Requires destroying a part of the station's tiles, walls, doors and machines.
/// </summary>
[RegisterComponent, Access(typeof(SabotageObjectivesSystem)), AutoGenerateComponentPause]
public sealed partial class StationIntegrityConditionComponent : Component
{
    /// <summary>
    /// Percent of the original station that has to be exceeded by the damage.
    /// </summary>
    [DataField]
    public float Threshold = 80f;

    [ViewVariables]
    public EntityUid? Grid;

    /// <summary>
    /// Number of parts when the objective was given.
    /// </summary>
    [ViewVariables]
    public int Baseline;

    /// <summary>
    /// Last counted integrity in percent.
    /// </summary>
    [ViewVariables]
    public float Integrity = 100f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}

/// <summary>
/// Requires making a part of the station's floor impossible to breathe on.
/// </summary>
[RegisterComponent, Access(typeof(SabotageObjectivesSystem)), AutoGenerateComponentPause]
public sealed partial class AirSabotageConditionComponent : Component
{
    /// <summary>
    /// Percents to pick from. Only tiles that were fine when the objective was given count, so not the outer hull or freezers.
    /// </summary>
    [DataField(required: true)]
    public List<int> Percents = new();

    /// <summary>
    /// Gets "percent".
    /// </summary>
    [DataField(required: true)]
    public LocId Title;

    [ViewVariables]
    public EntityUid? Grid;

    [ViewVariables]
    public int Target;

    /// <summary>
    /// Tiles that were breathable when the objective was given.
    /// </summary>
    [ViewVariables]
    public HashSet<Vector2i> Tiles = new();

    /// <summary>
    /// Last counted percent of these tiles that can't be breathed on.
    /// </summary>
    [ViewVariables]
    public float Unbreathable;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}

/// <summary>
/// Requires a station AI to have at least one of the laws from this board.
/// </summary>
[RegisterComponent, Access(typeof(SabotageObjectivesSystem))]
public sealed partial class HackedLawConditionComponent : Component
{
    [DataField(required: true)]
    public EntProtoId LawBoard;
}
