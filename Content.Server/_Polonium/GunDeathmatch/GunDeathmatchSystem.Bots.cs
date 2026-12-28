using System.Linq;
using Content.Server.Maps;
using Content.Server.NPC.HTN;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.CCVar;
using Content.Shared.NPC.Systems;
using Content.Shared.Preferences;
using Content.Shared.SSDIndicator;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Random;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Bots take the places on the arena nobody plays on and give them up as soon as somebody does.
/// </summary>
public sealed partial class GunDeathmatchSystem
{
    [Dependency] private IGameMapManager _gameMaps = default!;
    [Dependency] private NpcFactionSystem _faction = default!;

    /// <summary>
    /// Where a bot without an enemy in sight goes, see GunDeathmatchBotCompound.
    /// </summary>
    private const string MarchKey = "MarchCoordinates";

    /// <summary>
    /// A bot this close to where it was going picks another place.
    /// </summary>
    private const float MarchArrival = 3f;

    private readonly List<EntityCoordinates> _marchPoints = [];

    private int GetPlaces(GunDeathmatchRuleComponent rule)
    {
        return _gameMaps.GetSelectedMap() is { } map ? rule.Fighters.GetValueOrDefault(map.ID) : 0;
    }

    private void UpdateBots(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        var rule = match.Comp1;
        var players = CountPlayers(rule, null);

        // They have no reason to fight on an arena without players.
        var wanted = players > 0 && _cfg.GetCVar(CCVars.GundmBots);
        if (rule.Sides.Count == 0)
        {
            SetBots(match, null, wanted ? Math.Max(rule.Places - players, 0) : 0);
            return;
        }

        var strength = wanted ? Math.Max(rule.Places / rule.Sides.Count, rule.Sides.Max(side => CountPlayers(rule, side))) : 0;
        foreach (var side in rule.Sides)
        {
            SetBots(match, side, strength - CountPlayers(rule, side));
        }

        MarchBots(rule);
    }

    /// <summary>
    /// The bases are too far apart for two teams of bots to run into each other by chance, so they keep crossing the arena.
    /// </summary>
    private void MarchBots(GunDeathmatchRuleComponent rule)
    {
        foreach (var contestant in rule.Contestants.Values)
        {
            if (contestant.Bot == null
                || contestant.Body is not { } body
                || !IsFighting(body)
                || !TryComp<HTNComponent>(body, out var htn))
                continue;

            var here = Transform(body).Coordinates;
            if (htn.Blackboard.TryGetValue<EntityCoordinates>(MarchKey, out var target, EntityManager) && !_transform.InRange(here, target, MarchArrival))
                continue;

            _marchPoints.Clear();
            var points = EntityQueryEnumerator<GunDeathmatchVestPointComponent, TransformComponent>();
            while (points.MoveNext(out var point, out var xform))
            {
                // No team gets vests there, otherwise the bots would take all of them on their way.
                if (!point.Middle && xform.MapID == rule.Arena && !_transform.InRange(here, xform.Coordinates, rule.MarchDistance))
                    _marchPoints.Add(xform.Coordinates);
            }

            if (_marchPoints.Count > 0)
                htn.Blackboard.SetValue(MarchKey, _random.Pick(_marchPoints));
        }
    }

    /// <summary>
    /// Players that are in the match right now, in one team or in all of it.
    /// </summary>
    private int CountPlayers(GunDeathmatchRuleComponent rule, GunDeathmatchSide? side)
    {
        return rule.Contestants.Values.Count(contestant => contestant.Bot == null && IsPresent(contestant) && (side == null || contestant.Side == side));
    }

    private void SetBots(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchSide? side, int wanted)
    {
        var bots = match.Comp1.Contestants.Values.Where(contestant => contestant.Bot != null && (side == null || contestant.Side == side)).ToList();

        // A dead one goes unnoticed, and the weakest one leaves the smallest gap.
        foreach (var bot in bots.OrderBy(bot => bot.RespawnAt == null).ThenBy(bot => bot.Level).ThenBy(bot => bot.Points).Take(bots.Count - wanted))
        {
            match.Comp1.Contestants.Remove(bot.Id);
            if (bot.Body is { } body && IsFighting(body))
                QueueDel(body);
        }

        for (var i = bots.Count; i < wanted; i++)
        {
            var profile = HumanoidCharacterProfile.Random();
            var name = PickBotName(match.Comp1);
            SpawnBot(match, EnsureContestant(match, new NetUserId(Guid.NewGuid()), name, side, profile.WithName(name)));
        }
    }

    /// <summary>
    /// A name no other bot has. They repeat only when there are more bots than names.
    /// </summary>
    private string PickBotName(GunDeathmatchRuleComponent rule)
    {
        var taken = rule.Contestants.Values.Select(contestant => contestant.Name).ToHashSet();
        var names = _proto.Index(rule.BotNames).Values
            .Select(name => Loc.GetString("gun-deathmatch-bot-name", ("name", Loc.GetString(name))))
            .ToList();
        var free = names.Where(name => !taken.Contains(name)).ToList();
        return _random.Pick(free.Count > 0 ? free : names);
    }

    private void SpawnBot(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchContestant bot)
    {
        if (bot.Bot is not { } profile || PickSpawn(match.Comp1, bot.Side) is not { } point)
            return;

        var body = _stationSpawning.SpawnPlayerMob(point, null, profile, null);
        PrepareBody(match, body, bot);

        // Without a player behind it the body would fall asleep.
        RemComp<SSDIndicatorComponent>(body);
        EntityManager.AddComponents(body, match.Comp1.BotComponents);
    }

    /// <summary>
    /// Makes the bots attack whoever has just come to the arena, and a new bot attack every enemy.
    /// </summary>
    private void ProvokeBots(GunDeathmatchRuleComponent rule, GunDeathmatchContestant contestant, EntityUid body)
    {
        foreach (var other in rule.Contestants.Values)
        {
            if (other.Side == contestant.Side || other.Body is not { } target || !IsFighting(target))
                continue;

            if (contestant.Bot != null)
                _faction.AggroEntity(body, target);
            if (other.Bot != null)
                _faction.AggroEntity(target, body);
        }
    }
}
