// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.MartialArts;

/// <summary>
/// A style of unarmed combat.
/// </summary>
[Prototype]
public sealed partial class MartialArtPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The combos of this style. The first one that matches the last attacks and can be performed wins.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<MartialArtComboPrototype>> Combos = new();

    /// <summary>
    /// Extra damage of every unarmed hit.
    /// </summary>
    [DataField]
    public DamageSpecifier? BonusDamage;

    /// <summary>
    /// The type of the random extra damage of every unarmed hit.
    /// </summary>
    [DataField]
    public ProtoId<DamageTypePrototype> RandomDamageType = "Blunt";

    /// <summary>
    /// The highest random extra damage of every unarmed hit.
    /// </summary>
    [DataField]
    public int MaxRandomDamage;

    /// <summary>
    /// Stamina damage of every unarmed disarm.
    /// </summary>
    [DataField]
    public float DisarmStaminaDamage;

    /// <summary>
    /// An unarmed hit to the head kills a choked target that is out of stamina.
    /// </summary>
    [DataField]
    public bool NeckSnap;

    /// <summary>
    /// An unarmed hit from the ground knocks a standing target down for this long and gets the attacker back up.
    /// </summary>
    [DataField]
    public TimeSpan? LegSweepTime;

    /// <summary>
    /// Whether this style forbids shooting.
    /// </summary>
    [DataField]
    public bool ForbidsGuns;

    /// <summary>
    /// What the attacker shouts on some combos.
    /// </summary>
    [DataField]
    public List<LocId> Sayings = new();

    /// <summary>
    /// What the attacker shouts when the target is lying down.
    /// </summary>
    [DataField]
    public List<LocId> SayingsDowned = new();
}

/// <summary>
/// A sequence of unarmed attacks that ends with a special move.
/// </summary>
[Prototype]
public sealed partial class MartialArtComboPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The name shown to both sides.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// The attacks that make up the combo.
    /// </summary>
    [DataField(required: true)]
    public List<ComboAttackType> Attacks = new();

    /// <summary>
    /// What the combo does.
    /// </summary>
    [DataField(required: true)]
    public ComboMove Move;

    /// <summary>
    /// The type of <see cref="Damage"/>.
    /// </summary>
    [DataField]
    public ProtoId<DamageTypePrototype> DamageType = "Blunt";

    /// <summary>
    /// Damage of the combo.
    /// </summary>
    [DataField]
    public float Damage;

    /// <summary>
    /// Stamina damage of the combo.
    /// </summary>
    [DataField]
    public float StaminaDamage;

    /// <summary>
    /// How long the target is knocked down.
    /// </summary>
    [DataField]
    public TimeSpan KnockdownTime;

    /// <summary>
    /// How fast the target is thrown.
    /// </summary>
    [DataField]
    public float ThrowSpeed = 7f;

    /// <summary>
    /// Whether the knocked down target drops what it holds.
    /// </summary>
    [DataField]
    public bool DropItems = true;

    /// <summary>
    /// Whether the attacker can do it while lying down.
    /// </summary>
    [DataField]
    public bool CanDoWhileProne = true;
}

/// <summary>
/// The special moves that combos end with.
/// </summary>
public enum ComboMove : byte
{
    CqcSlam,
    CqcKick,
    CqcRestrain,
    CqcPressure,
    CqcConsecutive,
    JudoDiscombobulate,
    JudoEyePoke,
    JudoThrow,
    JudoArmbar,
    JudoWheelThrow,
    CarpGnashingTeeth,
    CarpKneeHaul,
    CarpCrashingWaves,
}
