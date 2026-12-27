// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Lets the mutated mob see further.
/// </summary>
[RegisterComponent, Access(typeof(MaxZoomMutationSystem))]
public sealed partial class MaxZoomMutationComponent : Component
{
    [DataField]
    public float Modifier = 1.1f;
}
