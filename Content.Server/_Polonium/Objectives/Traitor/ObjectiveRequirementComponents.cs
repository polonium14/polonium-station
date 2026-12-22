using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// The objective is only given to people with one of these jobs.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveRequirementsSystem))]
public sealed partial class JobRequirementComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> Jobs = new();
}

/// <summary>
/// Someone else with one of these jobs has to be alive, as they are the one carrying the item.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveRequirementsSystem))]
public sealed partial class JobPresentRequirementComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> Jobs = new();
}

/// <summary>
/// The objective is not given when there are fewer players on the server.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveRequirementsSystem))]
public sealed partial class MinPlayersRequirementComponent : Component
{
    [DataField(required: true)]
    public int Players;
}

/// <summary>
/// An entity with this component has to exist on a station.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveRequirementsSystem))]
public sealed partial class StationHasRequirementComponent : Component
{
    /// <summary>
    /// Name of the component to look for.
    /// </summary>
    [DataField(required: true)]
    public string Component = string.Empty;

    /// <summary>
    /// If true, the entity also needs to be a living player, like a station AI with somebody in it.
    /// </summary>
    [DataField]
    public bool RequireMind;
}
