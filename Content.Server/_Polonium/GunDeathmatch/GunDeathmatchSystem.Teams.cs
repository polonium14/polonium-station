using System.Linq;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.GameTicking;
using Robust.Shared.Random;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Matches between teams, where the points and the level are shared.
/// </summary>
public sealed partial class GunDeathmatchSystem
{
    private void StartTeams(GunDeathmatchRuleComponent rule)
    {
        rule.Sides.Clear();
        foreach (var team in rule.Teams)
        {
            rule.Sides.Add(new GunDeathmatchSide(1, _proto.Index(team)));
        }

        // Neither team owns a side of the arena.
        _random.Shuffle(rule.Sides);
        for (var i = 0; i < rule.Sides.Count; i++)
        {
            rule.Sides[i].Base = i;
        }
    }

    /// <summary>
    /// The team that needs a new player the most: the smaller one, or the one that is losing.
    /// </summary>
    private GunDeathmatchSide PickSide(GunDeathmatchRuleComponent rule)
    {
        return rule.Sides
            .OrderBy(side => CountPlayers(rule, side))
            .ThenBy(side => side.Level)
            .ThenBy(side => side.Points)
            .First();
    }

    // The number of members sets the price of a level, so somebody leaving may be enough to reach the next one.
    private void UpdateTeams(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        // Without players there are no bots either, and an empty team would climb for next to nothing.
        if (match.Comp1.Sides.Count == 0 || CountPlayers(match.Comp1, null) == 0)
            return;

        foreach (var side in match.Comp1.Sides)
        {
            if (side.Points >= GetCost(match, side))
                AddPoints(match, side, 0);
        }

        ShowTeams(match);
    }

    /// <summary>
    /// Shows everyone how the teams are doing.
    /// </summary>
    private void ShowTeams(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        if (match.Comp1.Sides.Count == 0)
            return;

        var teams = match.Comp1.Sides
            .Select(side => new GunDeathmatchTeamStatus(side.Team!.ID, side.Level, side.Points, GetCost(match, side), side.Weapons))
            .ToList();
        if (teams.SequenceEqual(match.Comp2.Teams))
            return;

        match.Comp2.Teams = teams;
        Dirty(match.Owner, match.Comp2);
    }

    private void AppendTeams(GunDeathmatchRuleComponent rule, ref RoundEndTextAppendEvent args)
    {
        foreach (var side in rule.Sides.OrderByDescending(side => side == rule.Winner))
        {
            args.AddLine(Loc.GetString("gun-deathmatch-results-team",
                ("team", Loc.GetString(side.Team!.Name)),
                ("color", side.Team.Color.ToHex()),
                ("level", side.Level)));

            var members = rule.Contestants.Values
                .Where(contestant => contestant.Side == side)
                .OrderByDescending(contestant => contestant.Earned)
                .ThenByDescending(contestant => contestant.Kills);
            foreach (var contestant in members)
            {
                args.AddLine(Loc.GetString("gun-deathmatch-results-member",
                    ("player", Escape(contestant.Name)),
                    ("points", contestant.Earned),
                    ("kills", contestant.Kills),
                    ("deaths", contestant.Deaths)));
            }

            args.AddLine("");
        }
    }
}
