using System.Linq;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Database;

namespace Content.Server._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    private const int Medals = 3;

    private void ReportKill(
        Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match,
        GunDeathmatchContestant victim,
        GunDeathmatchContestant? killer,
        List<GunDeathmatchHit> hits)
    {
        var rule = match.Comp1;
        var ladder = GetLadder(match.Comp2);

        victim.Deaths++;
        victim.RespawnAt = Timing.CurTime + rule.RespawnDelay;

        GunDeathmatchKillerInfo? card = null;
        if (killer != null)
        {
            var last = hits.Last(hit => hit.Attacker == killer.Id);
            var weapon = last.Weapon ?? GetWeapon(match.Comp2, killer);
            card = new GunDeathmatchKillerInfo(killer.Name, killer.Level, weapon, last.Kind == GunDeathmatchHitKind.Knife, GetHealthLeft(killer));
        }

        SendTo(victim.Id, new GunDeathmatchDiedEvent(victim.RespawnAt.Value, card));

        var leader = rule.Leader == victim;
        var helper = killer == null ? null : FindHelper(rule, victim, killer, hits);

        if (killer == null)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low, $"Gun Deathmatch: {victim.Name} ({victim.Id}) died on their own");
            AddPoints(match, victim, -rule.SuicidePenalty);
        }
        else
        {
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"Gun Deathmatch: {killer.Name} ({killer.Id}), level {killer.Level}, killed {victim.Name} ({victim.Id}), level {victim.Level}");
            ScoreKill(match, victim, killer, hits);
        }

        ScoreAssists(match, victim, killer, hits);
        UpdatePlaces(match);

        if (killer == null || card == null)
            TellSuicide(match, victim);
        else
            TellKill(match, killer, victim, helper, card, leader);

        UpdateLeader(match);
    }

    private void ScoreKill(
        Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match,
        GunDeathmatchContestant victim,
        GunDeathmatchContestant killer,
        List<GunDeathmatchHit> hits)
    {
        var rule = match.Comp1;
        var ladder = GetLadder(match.Comp2);
        var leader = rule.Leader == victim;
        var knife = hits.Where(hit => hit.Attacker == killer.Id && hit.Kind == GunDeathmatchHitKind.Knife).Sum(hit => hit.Damage);
        var stolen = knife >= rule.KnifeShare * GetMaxHealth(victim);

        killer.Kills++;
        killer.Streak++;
        if (leader)
            killer.LeaderKills++;
        if (stolen)
            killer.KnifeKills++;

        Reward(killer, rule.KillHeal);

        var team = killer.Side.Team != null;
        var points = leader ? rule.LeaderKillPoints : team && stolen ? rule.TeamKnifePoints : rule.KillPoints;
        SendTo(killer.Id, new GunDeathmatchScoredEvent(victim.Name, killer.Level == ladder.LastLevel ? 0 : points, true, stolen), rule.KillSound);

        if (killer.Level == ladder.LastLevel && hits.Last(hit => hit.Attacker == killer.Id).Kind == GunDeathmatchHitKind.Finale)
        {
            Win(match, killer.Side);
            return;
        }

        if (team && stolen)
            AddPoints(match, victim.Side, -rule.TeamKnifePoints);

        if (team || !stolen)
        {
            AddPoints(match, killer, points);
            return;
        }

        SetLevel(match, victim.Side, victim.Level - 1, victim.Points);
        SetLevel(match, killer.Side, killer.Level + 1, killer.Points);
    }

    private void ScoreAssists(
        Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match,
        GunDeathmatchContestant victim,
        GunDeathmatchContestant? killer,
        List<GunDeathmatchHit> hits)
    {
        if (match.Comp1.Winner != null)
            return;

        foreach (var (helper, damage) in GetHelpers(match.Comp1, victim, killer, hits))
        {
            var points = 0;
            foreach (var (needed, reward) in match.Comp1.AssistPoints)
            {
                if (damage >= needed)
                    points = Math.Max(points, reward);
            }

            if (points == 0)
                continue;

            helper.Assists++;
            var last = helper.Level == GetLadder(match.Comp2).LastLevel;
            SendTo(helper.Id, new GunDeathmatchScoredEvent(victim.Name, last ? 0 : points, false, false));
            AddPoints(match, helper, points);
        }
    }

    /// <summary>
    /// Everyone but the killer who has hurt the victim lately, and how much.
    /// </summary>
    private static IEnumerable<(GunDeathmatchContestant Helper, float Damage)> GetHelpers(
        GunDeathmatchRuleComponent rule,
        GunDeathmatchContestant victim,
        GunDeathmatchContestant? killer,
        List<GunDeathmatchHit> hits)
    {
        foreach (var attacker in hits.Where(hit => hit.Attacker != null).GroupBy(hit => hit.Attacker!.Value))
        {
            if (attacker.Key != killer?.Id && attacker.Key != victim.Id && rule.Contestants.TryGetValue(attacker.Key, out var helper))
                yield return (helper, attacker.Sum(hit => hit.Damage));
        }
    }

    /// <summary>
    /// Whoever helped the most, if it was worth any points.
    /// </summary>
    private static GunDeathmatchContestant? FindHelper(
        GunDeathmatchRuleComponent rule,
        GunDeathmatchContestant victim,
        GunDeathmatchContestant killer,
        List<GunDeathmatchHit> hits)
    {
        var needed = rule.AssistPoints.Keys.Min();
        return GetHelpers(rule, victim, killer, hits)
            .Where(helper => helper.Damage >= needed)
            .OrderByDescending(helper => helper.Damage)
            .Select(helper => helper.Helper)
            .FirstOrDefault();
    }

    private void AddPoints(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchContestant contestant, int points)
    {
        if (contestant.Level < GetLadder(match.Comp2).LastLevel)
            contestant.Earned = Math.Max(contestant.Earned + points, 0);

        AddPoints(match, contestant.Side, points);
    }

    /// <summary>
    /// Changes the points of a side. They can bring one level at most and never take one away.
    /// </summary>
    private void AddPoints(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchSide side, int points)
    {
        if (side.Level >= GetLadder(match.Comp2).LastLevel)
            return;

        var sum = Math.Max(side.Points + points, 0);
        var cost = GetCost(match, side);
        if (sum >= cost)
        {
            SetLevel(match, side, side.Level + 1, sum - cost);
            return;
        }

        side.Points = sum;
        ShowStanding(match, side);
    }

    private void SetLevel(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchSide side, int level, int points)
    {
        var ladder = GetLadder(match.Comp2);
        level = Math.Clamp(level, 1, ladder.LastLevel);
        if (level == side.Level)
            return;

        var up = level > side.Level;
        side.Level = level;
        side.Points = level == ladder.LastLevel ? 0 : Math.Clamp(points, 0, GetCost(match, side) - 1);
        ShowStanding(match, side);

        foreach (var contestant in match.Comp1.Contestants.Values)
        {
            if (contestant.Side != side)
                continue;

            QueueWeapon(match.Comp1, contestant);
            SendTo(contestant.Id, new GunDeathmatchLevelChangedEvent(level, up), up ? match.Comp1.LevelUpSound : match.Comp1.LevelLostSound);
        }

        if (up && ladder.GetStep(level).Announced)
            Announce(Loc.GetString("gun-deathmatch-announce-level", ("player", GetName(match.Comp1, side)), ("level", level)), match.Comp1.AnnouncementSound);
    }

    /// <summary>
    /// Points the side needs to leave its level.
    /// </summary>
    private int GetCost(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchSide side)
    {
        var cost = GetLadder(match.Comp2).GetStep(side.Level).Cost;
        if (side.Team == null)
            return cost;

        var members = match.Comp1.Contestants.Values.Count(contestant => contestant.Side == side && IsPresent(contestant));
        return Math.Max((int) MathF.Ceiling(cost * match.Comp1.TeamCostShare * members), 1);
    }

    /// <summary>
    /// Brings the numbers everyone sees in line with the score of a side.
    /// </summary>
    private void ShowStanding(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchSide side)
    {
        foreach (var contestant in match.Comp1.Contestants.Values)
        {
            if (contestant.Side == side)
                ShowStanding(match, contestant);
        }

        ShowTeams(match);
    }

    private void ShowStanding(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchContestant contestant)
    {
        if (!TryComp<GunDeathmatchFighterComponent>(contestant.Body, out var fighter))
            return;

        fighter.Team = contestant.Side.Team?.ID;
        fighter.Earned = contestant.Earned;
        fighter.Level = contestant.Level;
        fighter.Points = contestant.Points;
        fighter.Leader = match.Comp1.Leader == contestant;
        fighter.Place = contestant.Place;
        Dirty(contestant.Body.Value, fighter);
    }

    /// <summary>
    /// Finds the three with the most kills. Of those with the same number the one who died less often comes first.
    /// </summary>
    private void UpdatePlaces(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        var place = 0;
        foreach (var contestant in match.Comp1.Contestants.Values
                     .OrderByDescending(contestant => IsPresent(contestant) ? contestant.Kills : 0)
                     .ThenBy(contestant => contestant.Deaths)
                     .ThenByDescending(contestant => contestant.Level))
        {
            place++;
            var earned = place <= Medals && contestant.Kills > 0 && IsPresent(contestant) ? place : 0;
            if (contestant.Place == earned)
                continue;

            contestant.Place = earned;
            ShowStanding(match, contestant);
        }
    }

    private void UpdateLeader(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        // A team climbs together, so nobody in it can be ahead of the others.
        if (match.Comp1.Winner != null || match.Comp1.Sides.Count > 0)
            return;

        GunDeathmatchContestant? leader = null;
        var top = 0;
        foreach (var contestant in match.Comp1.Contestants.Values)
        {
            if (contestant.Level < top || !IsPresent(contestant))
                continue;

            leader = contestant.Level > top ? contestant : null;
            top = contestant.Level;
        }

        if (top < match.Comp1.LeaderFromLevel)
            leader = null;

        if (match.Comp2.TopLevel != top || match.Comp2.LeaderName != leader?.Name)
        {
            match.Comp2.TopLevel = top;
            match.Comp2.LeaderName = leader?.Name;
            Dirty(match.Owner, match.Comp2);
        }

        if (match.Comp1.Leader == leader)
            return;

        var old = match.Comp1.Leader;
        match.Comp1.Leader = leader;
        if (old != null)
            ShowStanding(match, old);

        if (leader == null)
            return;

        ShowStanding(match, leader);
        Announce(Loc.GetString("gun-deathmatch-announce-leader", ("player", leader.Name), ("level", leader.Level)), match.Comp1.AnnouncementSound);
    }

    private void Reward(GunDeathmatchContestant killer, float heal)
    {
        if (killer.Body is not { } body || !IsFighting(body))
            return;

        _damageable.HealEvenly(body, -heal);
        if (TryComp<BloodstreamComponent>(body, out var bloodstream))
            _bloodstream.TryModifyBleedAmount((body, bloodstream), -bloodstream.BleedAmount);
    }

    private int? GetHealthLeft(GunDeathmatchContestant contestant)
    {
        return contestant.Body is { } body && GetHealth(body) is { } health ? (int) MathF.Ceiling(health) : null;
    }

    private float GetMaxHealth(GunDeathmatchContestant contestant)
    {
        return contestant.Body is { } body && _thresholds.TryGetDeadThreshold(body, out var threshold) ? threshold.Value.Float() : 0f;
    }
}
