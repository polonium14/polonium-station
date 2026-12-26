// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Store;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Spy;

[Serializable, NetSerializable]
public enum SpyUplinkUiKey : byte
{
    Key,
}

/// <summary>
/// Sent from the PDA settings to open the spy uplink.
/// </summary>
[Serializable, NetSerializable]
public sealed class PdaShowSpyUplinkMessage : BoundUserInterfaceMessage;

/// <summary>
/// The window has opened and asks for its contents.
/// </summary>
[Serializable, NetSerializable]
public sealed class SpyUplinkQueryMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class SpyUplinkCollectMessage(ProtoId<ListingPrototype> reward) : BoundUserInterfaceMessage
{
    public readonly ProtoId<ListingPrototype> Reward = reward;
}

/// <summary>
/// Contents of the window for one viewer. A message instead of a state, because only spies may see the bounties.
/// </summary>
[Serializable, NetSerializable]
public sealed class SpyUplinkContentsMessage(
    List<SpyBountyInfo>? bounties,
    TimeSpan nextRefresh,
    List<ProtoId<ListingPrototype>> rewards) : BoundUserInterfaceMessage
{
    /// <summary>
    /// Null if the viewer is not a spy.
    /// </summary>
    public readonly List<SpyBountyInfo>? Bounties = bounties;

    public readonly TimeSpan NextRefresh = nextRefresh;

    public readonly List<ProtoId<ListingPrototype>> Rewards = rewards;
}

[Serializable, NetSerializable]
public enum SpyBountyStatus : byte
{
    Available,
    Claimed,

    /// <summary>
    /// The viewer cannot take it: wrong department or they are the target.
    /// </summary>
    Blocked,
}

[Serializable, NetSerializable]
public sealed record SpyBountyInfo(
    SpyBountyDifficulty Difficulty,
    SpyBountyStatus Status,
    string Name,
    string Description,
    SpriteSpecifier? Icon,
    EntProtoId? IconEntity,
    ProtoId<ListingPrototype> Reward);
