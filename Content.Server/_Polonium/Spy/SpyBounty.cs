// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Spy;
using Content.Shared.Objectives;
using Content.Shared.Store;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// One bounty from the current list.
/// </summary>
public sealed class SpyBounty
{
    public int Id;

    public required SpyBountyPrototype Proto;

    public required string Name;

    public required string Description;

    public SpriteSpecifier? Icon;

    public EntProtoId? IconEntity;

    public ProtoId<ListingPrototype> Reward;

    /// <summary>
    /// Whether <see cref="Reward"/> was taken out of the pool when it was drawn.
    /// </summary>
    public bool RewardRemoved;

    public bool Claimed;

    /// <summary>
    /// Names what the bounty is for. Two bounties with a common key are never on the same list.
    /// The first key is the one that counts for repeated targets.
    /// </summary>
    public required List<string> Keys;

    /// <summary>
    /// Any item from this group will do.
    /// </summary>
    public ProtoId<StealTargetGroupPrototype>? Group;

    /// <summary>
    /// Only these exact entities will do.
    /// </summary>
    public HashSet<EntityUid> Entities = new();

    /// <summary>
    /// Whom <see cref="Entities"/> belong to or who has to be on the photograph.
    /// </summary>
    public EntityUid? Person;

    /// <summary>
    /// Mind of <see cref="Person"/>.
    /// </summary>
    public EntityUid? PersonMind;

    public bool IsPhoto;

    /// <summary>
    /// Beacon the photograph has to be taken at.
    /// </summary>
    public EntProtoId? PhotoBeacon;
}
