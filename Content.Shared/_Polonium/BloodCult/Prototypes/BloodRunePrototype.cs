// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.Damage;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.BloodCult.Prototypes;

/// <summary>
/// Rune that can be drawn with a ritual dagger.
/// </summary>
[Prototype]
public sealed partial class BloodRunePrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The finished rune.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Rune;

    /// <summary>
    /// Ring of blood visible while the rune is being drawn.
    /// </summary>
    [DataField]
    public EntProtoId Unfinished = "CultRuneUnfinishedRegular";

    /// <summary>
    /// Place on the list of runes.
    /// </summary>
    [DataField]
    public int Order;

    /// <summary>
    /// How long it takes to draw the rune.
    /// </summary>
    [DataField]
    public TimeSpan DrawTime = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Width of the rune in tiles, has to be odd.
    /// </summary>
    [DataField]
    public int Size = 1;

    /// <summary>
    /// Damage taken by the cultist when they start drawing.
    /// </summary>
    [DataField]
    public DamageSpecifier? DrawDamage;

    /// <summary>
    /// Part of the cult's power needed to draw and invoke the rune.
    /// </summary>
    [DataField]
    public int RequiredPower;

    /// <summary>
    /// How many such runes a cult can have, zero for no limit.
    /// </summary>
    [DataField]
    public int Limit;

    /// <summary>
    /// Whether the station is told where the rune is being drawn.
    /// </summary>
    [DataField]
    public bool Announce;
}
