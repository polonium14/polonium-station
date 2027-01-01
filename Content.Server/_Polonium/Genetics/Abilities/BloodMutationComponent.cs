// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Changes how fast the mutated mob bleeds and how fast it makes new blood.
/// </summary>
[RegisterComponent, Access(typeof(BloodMutationSystem))]
public sealed partial class BloodMutationComponent : Component
{
    /// <summary>
    /// Multiplier for the blood lost by bleeding.
    /// </summary>
    [DataField]
    public float Bleeding = 1f;

    /// <summary>
    /// Multiplier for how fast bleeding stops on its own.
    /// </summary>
    [DataField]
    public float Clotting = 1f;

    /// <summary>
    /// Multiplier for blood regeneration, can't be 0 because it has to be reverted.
    /// </summary>
    [DataField]
    public float Refresh = 1f;
}
