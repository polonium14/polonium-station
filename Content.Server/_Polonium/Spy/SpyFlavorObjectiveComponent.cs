using Content.Shared.Dataset;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// Objective with a randomly put together title. It always counts as done, the player decides how to play it out.
/// </summary>
[RegisterComponent, Access(typeof(SpyFlavorObjectiveSystem))]
public sealed partial class SpyFlavorObjectiveComponent : Component
{
    /// <summary>
    /// Whole sentences. Each may use any of the <see cref="Parts"/> as a variable.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> Titles;

    /// <summary>
    /// Variable name and the dataset its value is drawn from.
    /// </summary>
    [DataField]
    public Dictionary<string, ProtoId<LocalizedDatasetPrototype>> Parts = new();
}
