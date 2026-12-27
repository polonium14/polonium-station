// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Humanoid.Prototypes;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Turns the mutated mob into something else until the mutation is removed.
/// </summary>
[RegisterComponent, Access(typeof(PolymorphMutationSystem))]
public sealed partial class PolymorphMutationComponent : Component
{
    /// <summary>
    /// What each species turns into when it gets the mutation.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<SpeciesPrototype>, ProtoId<PolymorphPrototype>> Species = new();

    /// <summary>
    /// What the species that aren't in <see cref="Species"/> turn into, nothing happens to them if this is null.
    /// </summary>
    [DataField]
    public ProtoId<PolymorphPrototype>? Default;

    /// <summary>
    /// What a mob that was never anything else (e.g. a monkey from the start of the round) turns into without the mutation.
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, ProtoId<PolymorphPrototype>> Reverts = new();
}
