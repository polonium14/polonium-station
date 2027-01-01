using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Sits on a stun ray improved by its replicator's modules.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(SharedReplicatorModuleSystem))]
public sealed partial class ReplicatorGunBoostComponent : Component
{
    [DataField, AutoNetworkedField]
    public float FireRateMultiplier = 1f;

    /// <summary>
    /// What the gun had before the first module, the bonuses are always counted from it.
    /// </summary>
    [DataField]
    public int? BaseCapacity;

    [DataField]
    public float? BaseRechargeCooldown;
}
