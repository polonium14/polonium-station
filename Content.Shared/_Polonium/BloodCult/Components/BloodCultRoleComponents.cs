// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Added to the mind role of a cultist.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BloodCultistRoleComponent : BaseMindRoleComponent;

/// <summary>
/// Added to the mind role of a construct or a soul that serves the cult.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BloodCultConstructRoleComponent : BaseMindRoleComponent;
