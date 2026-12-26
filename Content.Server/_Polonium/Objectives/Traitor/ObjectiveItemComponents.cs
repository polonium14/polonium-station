using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Gives the owner of the objective the items needed to complete it.
/// The items remember the objective through <see cref="ObjectiveItemComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveItemSystem))]
public sealed partial class GiveObjectiveItemsComponent : Component
{
    /// <summary>
    /// Items to give, put in the backpack if they fit.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Items = new();
}

/// <summary>
/// Links an item to the objective it was given for.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveItemSystem))]
public sealed partial class ObjectiveItemComponent : Component
{
    /// <summary>
    /// The objective this item belongs to. Null if it was spawned by hand.
    /// </summary>
    [ViewVariables]
    public EntityUid? Objective;
}

/// <summary>
/// Using this item replaces it with a bigger one, like a beacon calling in a bomb.
/// The new entity belongs to the same objective.
/// </summary>
[RegisterComponent, Access(typeof(ObjectiveItemSystem))]
public sealed partial class ObjectiveDeployerComponent : Component
{
    /// <summary>
    /// What gets placed under the user.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Prototype;
}
