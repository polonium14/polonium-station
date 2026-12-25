using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Chat;

/// <summary>
/// What its player types shows nowhere in the world: there is no typing indicator and no preview of the text.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class HiddenTypingComponent : Component;
