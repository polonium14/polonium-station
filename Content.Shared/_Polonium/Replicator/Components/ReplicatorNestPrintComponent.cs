using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Sits on sheets printed by a nest and keeps them from falling back in until somebody picks them up.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ReplicatorNestPrintComponent : Component;
