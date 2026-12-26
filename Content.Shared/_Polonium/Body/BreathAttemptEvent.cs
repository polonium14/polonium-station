// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._Polonium.Body;

/// <summary>
/// Raised on a mob before it takes a breath. Cancel it to keep the mob from breathing.
/// </summary>
[ByRefEvent]
public record struct BreathAttemptEvent(bool Cancelled = false);
