// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Changes how the mutated mob handles being hot or cold.
/// </summary>
[RegisterComponent, Access(typeof(TemperatureMutationSystem))]
public sealed partial class TemperatureMutationComponent : Component
{
    /// <summary>
    /// Added to the temperature below which the mob takes damage, in kelvins.
    /// </summary>
    [DataField]
    public float ColdOffset;

    /// <summary>
    /// Added to the temperature above which the mob takes damage, in kelvins.
    /// </summary>
    [DataField]
    public float HeatOffset;

    /// <summary>
    /// Multiplier for the heat that the mob can gain by shivering.
    /// </summary>
    [DataField]
    public float Shivering = 1f;

    /// <summary>
    /// Multiplier for the heat that the mob can lose by sweating.
    /// </summary>
    [DataField]
    public float Sweating = 1f;

    /// <summary>
    /// Multiplier for the heat from metabolism.
    /// </summary>
    [DataField]
    public float Metabolism = 1f;

    /// <summary>
    /// Multiplier for the other ways of regulating heat.
    /// </summary>
    [DataField]
    public float Regulation = 1f;

    /// <summary>
    /// Part of the damage from burning that is ignored.
    /// </summary>
    [DataField]
    public float FireProtection;
}
