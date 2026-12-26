// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Aura held in the hand that drinks blood, heals cultists and turns the gathered blood into weapons.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BloodRitesAuraComponent : Component
{
    /// <summary>
    /// Blood gathered so far.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 StoredBlood;

    /// <summary>
    /// Blood that can be taken from one body or puddle at a time.
    /// </summary>
    [DataField]
    public FixedPoint2 DrainAmount = 50;

    /// <summary>
    /// How long it takes to drain a body.
    /// </summary>
    [DataField]
    public TimeSpan DrainTime = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Range around the clicked puddle in which other puddles are drained too.
    /// </summary>
    [DataField]
    public float PuddleRange = 1.2f;

    /// <summary>
    /// Blood used to heal one point of damage.
    /// </summary>
    [DataField]
    public float HealCost = 2f;

    /// <summary>
    /// Blood used to give back one unit of blood.
    /// </summary>
    [DataField]
    public float BloodCost = 0.5f;

    /// <summary>
    /// How much more healing yourself costs.
    /// </summary>
    [DataField]
    public float SelfMultiplier = 2f;

    /// <summary>
    /// Reagents that count as blood in puddles.
    /// </summary>
    [DataField]
    public List<ProtoId<ReagentPrototype>> Reagents = new();

    /// <summary>
    /// Items that can be made of blood and their cost.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<EntProtoId, FixedPoint2> Crafts = new();

    /// <summary>
    /// Effect left where a puddle was drained.
    /// </summary>
    [DataField]
    public EntProtoId DrainEffect = "CultTileSpawnEffect";

    /// <summary>
    /// Sound of draining blood.
    /// </summary>
    [DataField]
    public SoundSpecifier? DrainSound;
}

/// <summary>
/// Crystal of blood that can be drained by another cultist's <see cref="BloodRitesAuraComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BloodOrbComponent : Component
{
    /// <summary>
    /// Blood inside.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 StoredBlood;
}
