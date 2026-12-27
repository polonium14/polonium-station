// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Added to a projectile shot by a mutation with <see cref="ChemSpikeMutationComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(ChemSpikeMutationSystem))]
public sealed partial class ChemSpikeProjectileComponent : Component
{
    [DataField]
    public EntityUid? Mutation;
}
