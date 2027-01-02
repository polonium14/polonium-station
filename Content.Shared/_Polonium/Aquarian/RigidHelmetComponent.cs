using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Aquarian;

/// <summary>
/// A hard helmet that encloses the head, so it does not fit over the dome of an aquarian. Soft hats do.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class RigidHelmetComponent : Component;
