// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation sends a short message straight to the target's mind.
/// PDA messaging but with your mind...
/// </summary>
[RegisterComponent, Access(typeof(TelepathyMutationSystem))]
public sealed partial class TelepathyMutationComponent : Component
{
    [DataField]
    public int MaxLength = 60;

    /// <summary>
    /// How far the target can be when the message is sent.
    /// </summary>
    [DataField]
    public float Range = 10f;
}
