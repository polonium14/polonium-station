using Content.Shared.Maps;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Lets a replicator build structures of the hive.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ReplicatorBuilderComponent : Component
{
    /// <summary>
    /// The hive builds only on this floor.
    /// </summary>
    [DataField]
    public ProtoId<ContentTileDefinition> Floor = "FloorReplicator";

    [ViewVariables]
    public ProtoId<ReplicatorStructurePrototype>? Selected;
}
