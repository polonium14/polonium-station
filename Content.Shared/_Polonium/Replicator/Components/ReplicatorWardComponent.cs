namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Worn gear that keeps replicators from teleporting the wearer and blunts what they deal.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorWardComponent : Component
{
    [DataField]
    public float DamageCoefficient = 0.2f;

    [DataField]
    public float StaminaCoefficient = 0.3f;
}
