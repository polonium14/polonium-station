// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// Raised on a pulled entity when its puller asks for a firmer hold.
/// </summary>
/// <param name="Puller">Who is pulling.</param>
/// <param name="Handled">The puller is grabbing, so the pull must not be toggled off.</param>
[ByRefEvent]
public record struct GrabAttemptEvent(EntityUid Puller, bool Handled = false);

/// <summary>
/// Raised on a pulled entity when it tries to break free on its own.
/// </summary>
[ByRefEvent]
public record struct GrabReleaseAttemptEvent(EntityUid Puller, bool Cancelled = false);
