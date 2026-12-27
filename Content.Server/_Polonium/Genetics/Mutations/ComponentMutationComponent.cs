// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Mutations;

/// <summary>
/// Adds or removes components from the target mob when mutated and reverts it when removed.
/// Things that the mob already had (or didn't have) before mutating are left alone.
/// </summary>
[RegisterComponent, Access(typeof(ComponentMutationSystem))]
public sealed partial class ComponentMutationComponent : Component
{
    /// <summary>
    /// Components added to the mutated entity when active.
    /// </summary>
    [DataField]
    public ComponentRegistry Added = new();

    /// <summary>
    /// Components removed from the mutated entity when active.
    /// When the mutation is removed the components are added back with the data from here.
    /// </summary>
    [DataField]
    public ComponentRegistry Removed = new();

    /// <summary>
    /// The part of <see cref="Added"/> that the current target really got from this mutation.
    /// </summary>
    [DataField]
    public HashSet<string> Applied = new();

    /// <summary>
    /// The part of <see cref="Removed"/> that the current target really lost to this mutation.
    /// </summary>
    [DataField]
    public HashSet<string> Taken = new();
}
