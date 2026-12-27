// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions.Components;
using Content.Shared.FixedPoint;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// While the spike shot by the mutation is embedded in a mob,
/// the mutated mob gets an action to send everything in its bloodstream through it.
/// </summary>
[RegisterComponent, Access(typeof(ChemSpikeMutationSystem))]
public sealed partial class ChemSpikeMutationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId<InstantActionComponent> Action;

    [DataField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// The spike that is currently embedded in a mob.
    /// </summary>
    [DataField]
    public EntityUid? Spike;

    /// <summary>
    /// The mob to transfer chemicals to.
    /// </summary>
    [DataField]
    public EntityUid? Victim;

    /// <summary>
    /// Limit on how many chemicals to take from the user's bloodstream.
    /// </summary>
    [DataField]
    public FixedPoint2 MaxQuantity = 30;
}
