using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Makes a cloaked replicator show itself while it sprints. Walking and drifting do not count.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ReplicatorSprintRevealComponent : Component
{
    /// <summary>
    /// Visibility gained per tile covered at a sprint.
    /// </summary>
    [DataField]
    public float VisibilityRate = 0.6f;
}
