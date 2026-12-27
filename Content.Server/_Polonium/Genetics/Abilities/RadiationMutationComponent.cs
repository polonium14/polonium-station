// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Stops the radiation source of the mutation when the mutated mob dies, so bodies in the morgue are safe.
/// </summary>
[RegisterComponent]
public sealed partial class RadiationMutationComponent : Component;
