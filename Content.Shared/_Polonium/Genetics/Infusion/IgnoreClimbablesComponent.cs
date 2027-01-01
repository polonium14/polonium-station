using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Genetics.Infusion;

/// <summary>
/// The mob can walk over tables and other things that you can climb on.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class IgnoreClimbablesComponent : Component;
