// SPDX-License-Identifier: AGPL-3.0-or-later
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Adds a line of text that only the cult and ghosts can read when examining this entity.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BloodCultExamineComponent : Component
{
    /// <summary>
    /// The text to show.
    /// </summary>
    [DataField(required: true)]
    public LocId Text;
}
