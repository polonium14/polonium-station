// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation puts a new item in the user's hands.
/// </summary>
[RegisterComponent, Access(typeof(ConjureMutationSystem))]
public sealed partial class ConjureMutationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Item;
}
