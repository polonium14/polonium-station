namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// The replicator is streaming nanites into something damaged.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorRepairingComponent : Component
{
    [ViewVariables]
    public EntityUid? Effect;
}
