// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation shows some of the things that the target said recently and its real name.
/// </summary>
[RegisterComponent, Access(typeof(MindReadMutationSystem))]
public sealed partial class MindReadMutationComponent : Component
{
    /// <summary>
    /// Probability of the target noticing it.
    /// </summary>
    [DataField]
    public float AlertChance = 0.2f;

    /// <summary>
    /// Chance of each remembered message being revealed.
    /// </summary>
    [DataField]
    public float MessageChance = 0.5f;
}
