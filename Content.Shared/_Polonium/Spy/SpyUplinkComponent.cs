// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Store;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Spy;

/// <summary>
/// Turns a PDA into a spy uplink: spies scan things with it and pick their rewards up from it.
/// Only its presence is networked, and only to people who may open the uplink.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SpyUplinkComponent : Component
{
    public override bool SessionSpecific => true;

    /// <summary>
    /// Rewards waiting to be picked up. Whoever holds the PDA can take them.
    /// </summary>
    [DataField]
    public List<ProtoId<ListingPrototype>> Rewards = new();

    /// <summary>
    /// Mind of the spy this uplink belongs to.
    /// </summary>
    [DataField]
    public EntityUid? OwnerMind;

    [DataField]
    public SoundSpecifier ScanStartSound = new SoundPathSpecifier("/Audio/Items/Medical/healthscanner.ogg");

    [DataField]
    public SoundSpecifier ScanEndSound = new SoundPathSpecifier("/Audio/Effects/beep1.ogg");
}
