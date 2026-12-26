// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// How firmly somebody is held. The values are also the severities of the pulling alerts.
/// </summary>
[Serializable, NetSerializable]
public enum GrabStage : byte
{
    No = 0,
    Soft = 1,
    Hard = 2,
    Suffocate = 3,
}
