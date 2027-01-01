// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Spy;

/// <summary>
/// The scan of a bounty target has ended.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class SpyScanDoAfterEvent : DoAfterEvent
{
    [DataField]
    public int Bounty;

    public SpyScanDoAfterEvent()
    {
    }

    public SpyScanDoAfterEvent(int bounty)
    {
        Bounty = bounty;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

/// <summary>
/// A spy has finished turning another PDA into their uplink.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class SpyMakeUplinkDoAfterEvent : SimpleDoAfterEvent;
