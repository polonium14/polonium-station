using Robust.Shared.Map;

namespace Content.Server._Polonium.Horror;

/// <summary>
/// Game rule that spawns its antagonist at a random vent on the station, like vent critters.
/// </summary>
[RegisterComponent, Access(typeof(HorrorRuleSystem))]
public sealed partial class HorrorRuleComponent : Component
{
    [ViewVariables]
    public EntityCoordinates? Coords;
}

/// <summary>
/// Objective to have so many horrors alive at once, the one with the objective included.
/// </summary>
[RegisterComponent, Access(typeof(HorrorRuleSystem))]
public sealed partial class HorrorBroodConditionComponent : Component
{
    [DataField(required: true)]
    public int Required;
}
