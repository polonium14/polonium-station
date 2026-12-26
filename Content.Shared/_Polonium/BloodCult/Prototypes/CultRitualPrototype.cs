// SPDX-License-Identifier: AGPL-3.0-or-later
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.BloodCult.Prototypes;

/// <summary>
/// Task that gives the cult power when finished.
/// </summary>
[Prototype]
public sealed partial class CultRitualPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Name shown to cultists.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// What has to be done.
    /// </summary>
    [DataField(required: true)]
    public LocId Description;

    /// <summary>
    /// Whether the whole cult works on it, instead of a single cultist.
    /// </summary>
    [DataField]
    public bool Shared;

    /// <summary>
    /// What moves the ritual forward.
    /// </summary>
    [DataField(required: true)]
    public CultDeed Deed;

    /// <summary>
    /// How many times it has to be done.
    /// </summary>
    [DataField]
    public int Goal = 1;

    /// <summary>
    /// Whether each time has to concern a different target.
    /// </summary>
    [DataField]
    public bool Unique;

    /// <summary>
    /// Power gained by the cult.
    /// </summary>
    [DataField(required: true)]
    public int Power;
}

/// <summary>
/// Things done by cultists that count towards rituals.
/// </summary>
public enum CultDeed : byte
{
    /// <summary>An animal was sacrificed.</summary>
    AnimalSacrificed,

    /// <summary>A member of the crew was sacrificed.</summary>
    CrewSacrificed,

    /// <summary>A member of command was sacrificed.</summary>
    CommandSacrificed,

    /// <summary>Somebody was converted or imprisoned.</summary>
    SoulTaken,

    /// <summary>The cult reached its limit of members.</summary>
    CultFull,

    /// <summary>A working camera was disabled.</summary>
    CameraBlinded,

    /// <summary>Somebody was made to hallucinate.</summary>
    Hallucination,

    /// <summary>Somebody was hit with a cult weapon.</summary>
    WeaponHit,

    /// <summary>Somebody was struck with the stunning spell.</summary>
    Stunned,

    /// <summary>A construct was made.</summary>
    ConstructMade,

    /// <summary>A rune was drawn, the target is the room it is in.</summary>
    RuneDrawn,
}
