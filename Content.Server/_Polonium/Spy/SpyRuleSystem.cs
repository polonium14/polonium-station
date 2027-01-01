// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Text;
using Content.Server.Objectives;
using Content.Server.Store.Conditions;
using Content.Server.Traitor.Uplink;
using Content.Shared._Polonium.Spy;
using Content.Shared.Antag;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Mind;
using Content.Shared.Random.Helpers;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Roles.Jobs;
using Content.Shared.Store;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// Draws the bounties and rewards shared by all spies.
/// </summary>
public sealed partial class SpyRuleSystem : GameRuleSystem<SpyRuleComponent>
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedJobSystem _job = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private SharedStoreSystem _store = default!;
    [Dependency] private SpyUplinkSystem _spyUplink = default!;
    [Dependency] private UplinkSystem _uplink = default!;

    /// <summary>
    /// A target may turn out to be missing or already on the list, so each bounty gets a few tries.
    /// </summary>
    private const int TriesPerBounty = 4;
    private const int MinTries = 10;
    private const int MaxTries = 25;

    [SubscribeLocalEvent]
    private void OnAntagSelected(Entity<SpyRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        if (!_mind.TryGetMind(args.EntityUid, out var mindId, out _) ||
            !_role.MindHasRole<SpyRoleComponent>(mindId, out var role))
            return;

        ent.Comp.Spies.Add(mindId);
        role.Value.Comp2.Rule = ent;

        var hasUplink = false;
        if (_uplink.FindUplinkTarget(args.EntityUid) is { } pda)
            hasUplink = _spyUplink.TryMakeUplink(pda, mindId);

        // An admin may make a spy long before the rule starts, and only a started rule refreshes the list on its own.
        if (ent.Comp.Refreshes == 0 && !GameTicker.IsGameRuleActive(ent.Owner))
            Refresh(ent);

        // This spy may now open the uplinks of others, whose state was withheld from them until now.
        _spyUplink.DirtyUplinks();

        var greeting = Loc.GetString("spy-role-greeting") + "\n" +
                       Loc.GetString(hasUplink ? "spy-role-greeting-uplink" : "spy-role-greeting-no-uplink");
        _antag.SendBriefing(args.EntityUid, greeting, null, ent.Comp.GreetSound);
    }

    protected override void ActiveTick(EntityUid uid, SpyRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        if (component.Spies.Count == 0 || _timing.CurTime < component.NextRefresh)
            return;

        Refresh((uid, component));
    }

    [SubscribeLocalEvent]
    private void OnObjectivesPrepend(Entity<SpyRuleComponent> ent, ref ObjectivesTextPrependEvent args)
    {
        var text = new StringBuilder(args.Text);
        foreach (var mindId in ent.Comp.Spies)
        {
            if (!TryComp<MindComponent>(mindId, out var mind) || !_role.MindHasRole<SpyRoleComponent>(mindId, out var role))
                continue;

            var claimed = role.Value.Comp2.Claimed;
            text.AppendLine();
            text.Append(Loc.GetString("spy-round-end-claimed",
                ("name", mind.CharacterName ?? Loc.GetString("generic-unknown-title")),
                ("count", claimed.Count),
                ("rewards", string.Join(", ", claimed.Select(GetRewardName)))));
        }

        args.Text = text.ToString();
    }

    public string GetRewardName(ProtoId<ListingPrototype> reward)
    {
        return ListingLocalisationHelpers.GetLocalisedNameOrEntityName(ProtoMan.Index(reward), ProtoMan);
    }

    /// <summary>
    /// Throws the current list of bounties away and makes a new one.
    /// </summary>
    public void Refresh(Entity<SpyRuleComponent> ent)
    {
        _machines = null;
        var comp = ent.Comp;
        var pool = comp.RewardPool ??= CreateRewardPool(ent);

        comp.LastClaimed.Clear();
        foreach (var bounty in comp.Bounties)
        {
            if (bounty.Claimed)
                comp.LastClaimed.Add(bounty.Keys[0]);
            else if (bounty.RewardRemoved && _random.Prob(comp.RewardReturnChance))
                pool.TryAdd(bounty.Reward, GetPrice(ProtoMan.Index(bounty.Reward)));
        }

        comp.Bounties.Clear();
        comp.NextRefresh = _timing.CurTime + comp.RefreshInterval;

        var hard = comp.BountyCounts.GetValueOrDefault(SpyBountyDifficulty.Hard);
        var allowedHard = Math.Min((int) (comp.Refreshes * comp.HardPerRefresh), hard);
        comp.Refreshes++;

        // Whatever could not be drawn moves to the next easier difficulty, so the list keeps its length.
        var missing = hard - allowedHard;
        missing += CreateBounties(ent, SpyBountyDifficulty.Hard, allowedHard);
        missing = CreateBounties(ent, SpyBountyDifficulty.Medium, comp.BountyCounts.GetValueOrDefault(SpyBountyDifficulty.Medium) + missing);
        CreateBounties(ent, SpyBountyDifficulty.Easy, comp.BountyCounts.GetValueOrDefault(SpyBountyDifficulty.Easy) + missing);

        _machines = null;
        _spyUplink.UpdateAllWindows();
    }

    /// <returns>How many bounties are missing.</returns>
    private int CreateBounties(Entity<SpyRuleComponent> ent, SpyBountyDifficulty difficulty, int count)
    {
        if (count <= 0)
            return 0;

        var kinds = new Dictionary<SpyBountyPrototype, float>();
        foreach (var proto in ProtoMan.EnumeratePrototypes<SpyBountyPrototype>())
        {
            if (proto.Difficulty == difficulty && ent.Comp.Spies.Any(mind => !IsBlockedByJob(proto, mind)))
                kinds[proto] = proto.Weight;
        }

        if (kinds.Count == 0)
            return count;

        for (var tries = Math.Clamp(count * TriesPerBounty, MinTries, MaxTries); tries > 0 && count > 0; tries--)
        {
            if (TryAddRandomBounty(ent, _random.Pick(kinds)))
                count--;
        }

        return count;
    }

    /// <summary>
    /// Draws a target and a reward for this kind of bounty and puts it on the current list.
    /// </summary>
    /// <returns>False if the station has no such target or it cannot be on this list.</returns>
    public bool TryAddBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto)
    {
        // Machines may have been built or destroyed since the last call.
        _machines = null;
        return TryAddRandomBounty(ent, proto);
    }

    private bool TryAddRandomBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto)
    {
        if (CreateBounty(ent, proto) is not { } bounty || !CanAdd(ent, bounty))
            return false;

        bounty.Id = ent.Comp.NextBountyId++;
        DrawReward(ent, bounty);
        ent.Comp.Bounties.Add(bounty);
        return true;
    }

    private bool CanAdd(Entity<SpyRuleComponent> ent, SpyBounty bounty)
    {
        if (ent.Comp.Bounties.Any(other => other.Keys.Any(bounty.Keys.Contains)))
            return false;

        var key = bounty.Keys[0];
        if (ent.Comp.LastClaimed.Contains(key))
            return false;

        var penalty = bounty.Person == null ? ent.Comp.RepeatPenalty : ent.Comp.PersonRepeatPenalty;
        return !_random.Prob(Math.Clamp(ent.Comp.ClaimedTargets.GetValueOrDefault(key) * penalty, 0f, 1f));
    }

    #region Rewards

    private Dictionary<ProtoId<ListingPrototype>, FixedPoint2> CreateRewardPool(Entity<SpyRuleComponent> ent)
    {
        var pool = new Dictionary<ProtoId<ListingPrototype>, FixedPoint2>();
        var locked = ent.Comp.Ammunition.Values.SelectMany(ammo => ammo).ToHashSet();

        foreach (var listing in _store.GetAvailableListings(ent, null, ent.Comp.RewardCategories, ent))
        {
            // What depends on the buyer makes no sense for a list shared by all spies.
            if (listing.ProductEntity == null ||
                listing.Conditions?.Any(condition => condition is not (StoreWhitelistCondition or ListingLimitedStockCondition)) == true ||
                ent.Comp.BlockedRewards.Contains(listing.ID) ||
                locked.Contains(listing.ID))
                continue;

            pool[listing.ID] = GetPrice(listing);
        }

        return pool;
    }

    private static FixedPoint2 GetPrice(ListingData listing)
    {
        return listing.OriginalCost.GetValueOrDefault(UplinkSystem.TelecrystalCurrencyPrototype);
    }

    private void DrawReward(Entity<SpyRuleComponent> ent, SpyBounty bounty)
    {
        var pool = ent.Comp.RewardPool ??= CreateRewardPool(ent);
        bounty.Reward = ent.Comp.FallbackReward;

        // Once a difficulty runs out of rewards, the easier ones have to do.
        for (var difficulty = (int) bounty.Proto.Difficulty; difficulty >= 0; difficulty--)
        {
            if (!ent.Comp.RewardPrices.TryGetValue((SpyBountyDifficulty) difficulty, out var range))
                continue;

            var candidates = pool
                .Where(pair => pair.Value >= range.Min && pair.Value <= range.Max)
                .Select(pair => pair.Key)
                .Where(reward => ent.Comp.Bounties.All(other => other.Reward != reward))
                .ToList();
            if (candidates.Count == 0)
                continue;

            bounty.Reward = _random.Pick(candidates);
            bounty.RewardRemoved = _random.Prob(ent.Comp.RewardRemoveChance);
            if (bounty.RewardRemoved)
                pool.Remove(bounty.Reward);
            return;
        }
    }

    #endregion

    /// <summary>
    /// Marks a bounty as done and hands its reward out.
    /// </summary>
    public void Claim(Entity<SpyRuleComponent> ent, SpyBounty bounty, Entity<SpyRoleComponent> role)
    {
        bounty.Claimed = true;
        role.Comp.Claimed.Add(bounty.Reward);

        var key = bounty.Keys[0];
        ent.Comp.ClaimedTargets[key] = ent.Comp.ClaimedTargets.GetValueOrDefault(key) + 1;

        if (ent.Comp.RewardPool is not { } pool || !ent.Comp.Ammunition.TryGetValue(bounty.Reward, out var ammunition))
            return;

        foreach (var ammo in ammunition)
        {
            pool.TryAdd(ammo, GetPrice(ProtoMan.Index(ammo)));
        }
    }

    /// <summary>
    /// Whether this spy is kept from a bounty by their department or because it is about them.
    /// </summary>
    public bool IsBlocked(SpyBounty bounty, EntityUid mind)
    {
        return bounty.PersonMind == mind || IsBlockedByJob(bounty.Proto, mind);
    }

    private bool IsBlockedByJob(SpyBountyPrototype proto, EntityUid mind)
    {
        return proto.DepartmentBlacklist.Count > 0 &&
               _job.MindTryGetJobId(mind, out var job) &&
               job is { } jobId &&
               _job.TryGetAllDepartments(jobId, out var departments) &&
               departments.Any(department => proto.DepartmentBlacklist.Contains(department.ID));
    }
}
