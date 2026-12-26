using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// Marks the grid of an infiltrator cruiser. Only grids with it may fly to the infiltrator base.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class InfiltratorShuttleComponent : Component;
