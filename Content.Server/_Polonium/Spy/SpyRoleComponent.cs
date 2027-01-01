// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Roles.Components;
using Content.Shared.Store;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// Mind role of a spy.
/// </summary>
[RegisterComponent, Access(typeof(SpyRuleSystem), typeof(SpyUplinkSystem))]
public sealed partial class SpyRoleComponent : BaseMindRoleComponent
{
    /// <summary>
    /// Game rule whose bounties this spy can claim.
    /// </summary>
    [DataField]
    public EntityUid? Rule;

    /// <summary>
    /// PDA that currently works as the uplink of this spy.
    /// </summary>
    [DataField]
    public EntityUid? Uplink;

    /// <summary>
    /// Rewards of every bounty this spy has claimed, for the round end summary.
    /// </summary>
    [DataField]
    public List<ProtoId<ListingPrototype>> Claimed = new();
}
