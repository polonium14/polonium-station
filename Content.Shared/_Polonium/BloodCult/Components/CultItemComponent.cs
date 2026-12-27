// SPDX-License-Identifier: AGPL-3.0-or-later
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Item of the cult. Knocks down anyone else who tries to use it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CultItemComponent : Component
{
    /// <summary>
    /// How long the unworthy user stays on the floor.
    /// </summary>
    [DataField]
    public TimeSpan KnockdownDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Whether hitting somebody with it counts as drawing blood for the cult and sets off the stunning mark.
    /// </summary>
    [DataField]
    public bool Weapon;
}
