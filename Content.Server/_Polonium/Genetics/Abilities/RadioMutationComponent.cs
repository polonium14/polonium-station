// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Radio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Gives the mutated mob intrinsic radio channels.
/// </summary>
[RegisterComponent, Access(typeof(RadioMutationSystem))]
public sealed partial class RadioMutationComponent : Component
{
    [DataField(required: true)]
    public HashSet<ProtoId<RadioChannelPrototype>> Channels = new();

    /// <summary>
    /// Channels that the mob can hear only because of the mutation.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<RadioChannelPrototype>> AddedActive = new();

    /// <summary>
    /// Channels that the mob can talk on only because of the mutation.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<RadioChannelPrototype>> AddedTransmitters = new();
}
