using System.Linq;
using Content.Server.Maps;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.NPC.Systems;
using Content.Shared.Preferences;
using Content.Shared.SSDIndicator;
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

    private int GetPlaces(GunDeathmatchRuleComponent rule)
    {
        return _gameMaps.GetSelectedMap() is { } map ? rule.Fighters.GetValueOrDefault(map.ID) : 0;
    }

    private void UpdateBots(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        var bots = match.Comp1.Contestants.Values.Where(contestant => contestant.Bot != null).ToList();
        var players = match.Comp1.Contestants.Values.Count(contestant => contestant.Bot == null && IsPresent(contestant));

        // They have no reason to fight on an arena without players.
        var wanted = players == 0 ? 0 : Math.Max(match.Comp1.Places - players, 0);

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
            SpawnBot(match, EnsureContestant(match, new NetUserId(Guid.NewGuid()), name, profile.WithName(name)));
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
        if (bot.Bot is not { } profile || PickSpawn(match.Comp1) is not { } point)
            return;

        var body = _stationSpawning.SpawnPlayerMob(point, null, profile, null);
        PrepareBody(match, body, bot);

        // Without a player behind it the body would fall asleep.
        RemComp<SSDIndicatorComponent>(body);
        EntityManager.AddComponents(body, match.Comp1.BotComponents);
    }

    /// <summary>
    /// Makes the bots attack whoever has just come to the arena, and a new bot attack everyone.
    /// </summary>
    private void ProvokeBots(GunDeathmatchRuleComponent rule, GunDeathmatchContestant contestant, EntityUid body)
    {
        foreach (var other in rule.Contestants.Values)
        {
            if (other == contestant || other.Body is not { } target || !IsFighting(target))
                continue;

            if (contestant.Bot != null)
                _faction.AggroEntity(body, target);
            if (other.Bot != null)
                _faction.AggroEntity(target, body);
        }
    }
}
