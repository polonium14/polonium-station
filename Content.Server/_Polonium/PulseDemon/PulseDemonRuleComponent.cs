using Robust.Shared.Map;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// Game rule that spawns its antagonist in a powered cable on the station.
/// </summary>
[RegisterComponent, Access(typeof(PulseDemonRuleSystem))]
public sealed partial class PulseDemonRuleComponent : Component
{
    [ViewVariables]
    public EntityCoordinates? Coords;

    /// <summary>
    /// A cable has to carry this many watts, so that the demon doesn't starve where it spawns. It should be as much as the demon draws.
    /// </summary>
    [DataField]
    public float MinSupply = 500f;
}

/// <summary>
/// Objective to hijack so many APCs. The number comes from <see cref="Content.Server.Objectives.Components.NumberObjectiveComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(PulseDemonRuleSystem))]
public sealed partial class PulseDemonHijackConditionComponent : Component;

/// <summary>
/// Objective to drain so much energy. The number of <see cref="Unit"/>s comes from
/// <see cref="Content.Server.Objectives.Components.NumberObjectiveComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(PulseDemonRuleSystem))]
public sealed partial class PulseDemonDrainConditionComponent : Component
{
    /// <summary>
    /// How many joules one point of the objective's number is.
    /// </summary>
    [DataField]
    public float Unit = 1_000_000f;
}
