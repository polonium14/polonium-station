// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation makes a random limb of the user fall off.
/// </summary>
[RegisterComponent, Access(typeof(AutotomyMutationSystem))]
public sealed partial class AutotomyMutationComponent : Component;
