// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// A mob that somebody has just thrown. It knocks over and hurts whoever it hits on the way.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(GrabThrownSystem))]
public sealed partial class GrabThrownComponent : Component
{
    /// <summary>
    /// Damage the thrown mob takes when it lands.
    /// </summary>
    [ViewVariables]
    public DamageSpecifier? LandDamage;

    /// <summary>
    /// The thrower and everybody already hit.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Ignored = new();
}
