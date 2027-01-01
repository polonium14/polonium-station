// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the mutated mob burst when it dies, which disorients everyone nearby.
/// </summary>
[RegisterComponent, Access(typeof(MartyrdomMutationSystem))]
public sealed partial class MartyrdomMutationComponent : Component
{
    [DataField]
    public float Range = 2f;

    [DataField]
    public TimeSpan Knockdown = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How long borgs are stunned for, blood is bad for sensors.
    /// </summary>
    [DataField]
    public TimeSpan SiliconStun = TimeSpan.FromSeconds(6);

    [DataField]
    public Dictionary<EntProtoId<StatusEffectComponent>, TimeSpan> Effects = new();
}
