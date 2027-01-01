// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation adds reagents to the user's bloodstream, then after some time it adds other ones.
/// </summary>
[RegisterComponent, Access(typeof(InjectChemicalsMutationSystem))]
[AutoGenerateComponentPause]
public sealed partial class InjectChemicalsMutationComponent : Component
{
    [DataField(required: true)]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();

    [DataField(required: true)]
    public LocId Popup;

    /// <summary>
    /// Reagents to add after <see cref="ComedownDelay"/>.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> ComedownReagents = new();

    [DataField(required: true)]
    public LocId ComedownPopup;

    [DataField]
    public TimeSpan ComedownDelay = TimeSpan.FromSeconds(25);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextComedown;
}
