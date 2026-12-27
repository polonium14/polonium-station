using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A status effect that makes every slime treat a creature as its own.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SlimeFriendStatusEffectComponent : Component;
