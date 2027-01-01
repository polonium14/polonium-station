using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// A machine of the hive. Only replicators can open its interface.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ReplicatorMachineComponent : Component;
