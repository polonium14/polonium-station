namespace Content.Server._Polonium.Replicator.Components;

/// <summary>
/// An unclaimed ghost role that came out of a machine of the hive.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorShellComponent : Component
{
    [ViewVariables]
    public EntityUid? Machine;
}
