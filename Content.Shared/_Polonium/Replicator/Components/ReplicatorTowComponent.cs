namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Lets a replicator drag what the nest can eat without being slowed down by it.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorTowComponent : Component
{
    [DataField]
    public float PulledFrictionModifier = 0.2f;

    [DataField]
    public float WeightlessAccelerationModifier = 1f;
}
