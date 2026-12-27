using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A status effect that keeps a creature on its feet on slippery floors.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NoSlipStatusEffectComponent : Component;
