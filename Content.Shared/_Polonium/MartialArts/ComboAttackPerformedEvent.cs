// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._Polonium.MartialArts;

/// <summary>
/// Raised on an attacker after an attack that can be a part of a combo.
/// </summary>
/// <param name="Target">Who was attacked.</param>
/// <param name="Weapon">What was used. It is the attacker for unarmed attacks.</param>
/// <param name="Type">The kind of the attack.</param>
[ByRefEvent]
public readonly record struct ComboAttackPerformedEvent(EntityUid Target, EntityUid Weapon, ComboAttackType Type);

public enum ComboAttackType : byte
{
    Harm,
    Disarm,
    Grab,
}
