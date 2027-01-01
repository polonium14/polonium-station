// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Spy;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// Keeps the list of bounties shared by all spies of this game rule.
/// Never networked: a spy only gets what their uplink window shows.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SpyRuleSystem), typeof(SpyUplinkSystem))]
public sealed partial class SpyRuleComponent : Component
{
    [DataField]
    public SoundSpecifier GreetSound = new SoundPathSpecifier("/Audio/Misc/thief_greeting.ogg");

    /// <summary>
    /// Minds of all spies of this rule.
    /// </summary>
    [DataField]
    public HashSet<EntityUid> Spies = new();

    #region Bounties

    /// <summary>
    /// Time between two lists of bounties.
    /// </summary>
    [DataField]
    public TimeSpan RefreshInterval = TimeSpan.FromMinutes(12);

    /// <summary>
    /// How many bounties of each difficulty are on the list.
    /// </summary>
    [DataField]
    public Dictionary<SpyBountyDifficulty, int> BountyCounts = new()
    {
        { SpyBountyDifficulty.Easy, 4 },
        { SpyBountyDifficulty.Medium, 2 },
        { SpyBountyDifficulty.Hard, 2 },
    };

    /// <summary>
    /// How many hard bounties each refresh adds, up to the count above. The first list has none.
    /// Bounties that are missing because of this become medium ones.
    /// </summary>
    [DataField]
    public float HardPerRefresh = 1f;

    /// <summary>
    /// How much likelier each past claim makes it that a target will not be drawn again.
    /// </summary>
    [DataField]
    public float RepeatPenalty = 0.33f;

    /// <summary>
    /// Same as <see cref="RepeatPenalty"/>, but for people.
    /// </summary>
    [DataField]
    public float PersonRepeatPenalty = 0.5f;

    /// <summary>
    /// How long a person is paralyzed after something was taken off them.
    /// </summary>
    [DataField]
    public TimeSpan VictimStunTime = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long it takes to turn another PDA into an uplink.
    /// </summary>
    [DataField]
    public TimeSpan MakeUplinkTime = TimeSpan.FromSeconds(10);

    [ViewVariables]
    public List<SpyBounty> Bounties = new();

    [ViewVariables]
    public int NextBountyId = 1;

    [ViewVariables]
    public int Refreshes;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRefresh;

    /// <summary>
    /// How many times each target was claimed.
    /// </summary>
    [ViewVariables]
    public Dictionary<string, int> ClaimedTargets = new();

    /// <summary>
    /// Targets claimed on the previous list. They are never drawn twice in a row.
    /// </summary>
    [ViewVariables]
    public HashSet<string> LastClaimed = new();

    #endregion

    #region Rewards

    /// <summary>
    /// Store categories the rewards come from.
    /// </summary>
    [DataField(required: true)]
    public HashSet<ProtoId<StoreCategoryPrototype>> RewardCategories = new();

    /// <summary>
    /// Listings that never become a reward.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ListingPrototype>> BlockedRewards = new();

    /// <summary>
    /// Listings that become a reward only after someone was given the weapon they belong to.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<ListingPrototype>, List<ProtoId<ListingPrototype>>> Ammunition = new();

    /// <summary>
    /// Price range of the rewards for each difficulty, both ends included.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<SpyBountyDifficulty, SpyPriceRange> RewardPrices = new();

    /// <summary>
    /// Given when nothing else is left.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<ListingPrototype> FallbackReward;

    /// <summary>
    /// Chance that a drawn reward will not be drawn again.
    /// </summary>
    [DataField]
    public float RewardRemoveChance = 0.8f;

    /// <summary>
    /// Chance that a removed reward comes back if nobody has claimed its bounty.
    /// </summary>
    [DataField]
    public float RewardReturnChance = 0.4f;

    /// <summary>
    /// Rewards that can still be drawn, with their prices. Null until the first list is made.
    /// </summary>
    [ViewVariables]
    public Dictionary<ProtoId<ListingPrototype>, FixedPoint2>? RewardPool;

    #endregion
}

[DataDefinition]
public sealed partial class SpyPriceRange
{
    [DataField(required: true)]
    public FixedPoint2 Min;

    [DataField(required: true)]
    public FixedPoint2 Max;
}
