using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Marks a structure placed from the build menu, so the next one of its kind can cost more.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorHiveStructureComponent : Component
{
    [DataField]
    public ProtoId<ReplicatorStructurePrototype>? Structure;
}
