// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Server._Polonium.BloodCult.Components;

/// <summary>
/// Objective shared by the whole cult: either gathering power or calling Nar'Sie.
/// </summary>
[RegisterComponent]
public sealed partial class BloodCultObjectiveComponent : Component
{
    /// <summary>
    /// Whether Nar'Sie has to be called, instead of filling the power.
    /// </summary>
    [DataField]
    public bool Summoning;
}
