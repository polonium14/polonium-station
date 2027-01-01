using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// The colossus is feeding its beacon: it cannot move, shoot or use its abilities.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ReplicatorColossusLinkedComponent : Component;
