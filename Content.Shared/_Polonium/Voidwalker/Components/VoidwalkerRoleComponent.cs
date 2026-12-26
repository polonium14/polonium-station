using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Voidwalker.Components;

/// <summary>
/// Added to mind role entities to tag that they are a voidwalker.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class VoidwalkerRoleComponent : BaseMindRoleComponent;
