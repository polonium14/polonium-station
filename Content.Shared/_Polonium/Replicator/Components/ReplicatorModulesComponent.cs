using Content.Shared.StatusIcon;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// The class and the module stages a replicator has grown in the evolution chamber.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), Access(typeof(SharedReplicatorModuleSystem))]
public sealed partial class ReplicatorModulesComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<ReplicatorClassPrototype>? Class;

    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<ReplicatorModulePrototype>, int> Stages = new();

    [DataField]
    public int MaxStages = 5;

    /// <summary>
    /// The class and every grown module put together, refreshed whenever they change.
    /// </summary>
    [ViewVariables]
    public ReplicatorModuleModifiers Modifiers = new();

    /// <summary>
    /// How much more blunt damage than the form's health it takes to break the shell apart.
    /// </summary>
    [DataField]
    public float HullBreakMultiplier = 1.3f;

    /// <summary>
    /// How much more damage of any kind than the form's health it takes to destroy the shell outright.
    /// The inherited silicon destruction thresholds are moved up to this, so they cannot fire before death.
    /// </summary>
    [DataField]
    public float OverkillMultiplier = 2f;

    /// <summary>
    /// The time it takes to pry a door open is multiplied by this for every installed stage.
    /// </summary>
    [DataField]
    public float PryTimePerStage = 0.85f;

    /// <summary>
    /// Shown to the hive over a replicator that has no class yet.
    /// </summary>
    [DataField]
    public ProtoId<StatusIconPrototype> Icon = "ReplicatorHiveUnclassed";

    [DataField]
    public ProtoId<StatusIconPrototype> QueenIcon = "ReplicatorHiveQueen";
}
