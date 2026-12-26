using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// Where an eldritch horror can use an ability.
/// </summary>
[Flags]
public enum HorrorActionState : byte
{
    None = 0,
    Free = 1 << 0,
    Infesting = 1 << 1,
    Controlling = 1 << 2,
    Latched = 1 << 3,
}

/// <summary>
/// Marks an action prototype as an eldritch horror ability.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class HorrorActionComponent : Component
{
    [DataField(required: true)]
    public HorrorActionState States;
}
