using System.Linq;
using Content.Server._Polonium.Spawners;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared._Shitmed.Body;
using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Examine;
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Movement.Systems;
using Content.Shared.Preferences;
using Content.Shared.Spawners.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchSystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private StationSpawningSystem _stationSpawning = default!;

    private readonly List<(EntityCoordinates Point, bool Seen, bool Taken, float Distance)> _spawns = [];
    private readonly List<MapCoordinates> _enemies = [];
    private readonly List<MapCoordinates> _friends = [];

    /// <summary>
    /// A teammate closer than this to a spawn point stands on it.
    /// </summary>
    private const float FriendClearance = 0.8f;

    private void InitializeSpawning()
    {
        SubscribeLocalEvent<PlayerBeforeSpawnEvent>(OnBeforeSpawn);
        SubscribeLocalEvent<GhostAttemptHandleEvent>(OnGhostAttempt);
    }

    private void OnBeforeSpawn(PlayerBeforeSpawnEvent args)
    {
        if (args.Handled || !TryGetMatch(out var match))
            return;

        var contestant = EnsureContestant(match.Value, args.Player.UserId, args.Profile.Name);
        if (PickSpawn(match.Value.Comp1, contestant.Side) is not { } point)
            return;

        if (contestant.Body is { } old && IsFighting(old))
            QueueDel(old);

        var body = _stationSpawning.SpawnPlayerMob(point, null, args.Profile, args.Station);
        PrepareBody(match.Value, body, contestant);

        if (!_mind.TryGetMind(args.Player.UserId, out var mind))
        {
            mind = _mind.CreateMind(args.Player.UserId, args.Profile.Name);
            _mind.SetUserId(mind.Value, args.Player.UserId);
        }

        _mind.TransferTo(mind.Value, body, ghostCheckOverride: true);
        args.Handled = true;

        if (contestant.Greeted)
            return;

        contestant.Greeted = true;
        var rules = contestant.Side.Team is { } team
            ? Loc.GetString("gun-deathmatch-hint-team", ("team", Loc.GetString(team.Name)))
            : Loc.GetString("gun-deathmatch-hint");
        SendTo(contestant.Id, new GunDeathmatchAnnouncementEvent(rules));
        _chat.DispatchServerMessage(args.Player, rules);
    }

    private GunDeathmatchContestant EnsureContestant(
        Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match,
        NetUserId player,
        string name,
        GunDeathmatchSide? side = null,
        HumanoidCharacterProfile? bot = null)
    {
        if (match.Comp1.Contestants.TryGetValue(player, out var contestant))
        {
            contestant.Name = name;
            return contestant;
        }

        side ??= match.Comp1.Sides.Count > 0 ? PickSide(match.Comp1) : new GunDeathmatchSide(GetLowestLevel(match.Comp1));
        contestant = new GunDeathmatchContestant(player, name, side, bot);
        match.Comp1.Contestants.Add(player, contestant);
        UpdateLeader(match);
        return contestant;
    }

    private int GetLowestLevel(GunDeathmatchRuleComponent rule)
    {
        return rule.Contestants.Values.Where(IsPresent).Select(contestant => contestant.Level).DefaultIfEmpty(1).Min();
    }

    private void PrepareBody(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, EntityUid body, GunDeathmatchContestant contestant)
    {
        foreach (var removed in match.Comp1.RemovedComponents)
        {
            RemComp(body, Factory.GetRegistration(removed).Type);
        }

        EntityManager.AddComponents(body, match.Comp1.BodyComponents);
        _damageable.SetDamageModifierSetId(body, match.Comp1.DamageModifiers);
        _movement.RefreshMovementSpeedModifiers(body);

        // Broken and torn off limbs would outlast the healing for a kill.
        EnsureComp<WholeBodyDamageComponent>(body).KeepLimbs = true;
        EnsureComp<SkipDamageBridgeComponent>(body);

        // Blood is only for looks here, and some species have none.
        if (HasComp<BloodstreamComponent>(body))
            _bloodstream.SetBloodLossThreshold(body, 0f);

        _stationSpawning.EquipStartingGear(body, contestant.Side.Team?.Gear ?? match.Comp1.Gear);

        contestant.Body = body;
        contestant.RespawnAt = null;
        contestant.Streak = 0;
        ProvokeBots(match.Comp1, contestant, body);

        var state = EnsureComp<GunDeathmatchBodyComponent>(body);
        state.Player = contestant.Id;

        var fighter = EnsureComp<GunDeathmatchFighterComponent>(body);
        fighter.ProtectedUntil = Timing.CurTime + match.Comp1.ProtectionTime;
        ShowStanding(match, contestant);

        _actions.AddAction(body, ref state.ReloadAction, ReloadAction);
        GiveStep((body, state), match.Comp2, contestant);
    }

    /// <summary>
    /// One of the spawn points that are the furthest from living enemies and out of their sight.
    /// A team appears in its own base, if the arena has any.
    /// </summary>
    private EntityCoordinates? PickSpawn(GunDeathmatchRuleComponent rule, GunDeathmatchSide side)
    {
        _enemies.Clear();
        _friends.Clear();
        var fighters = EntityQueryEnumerator<GunDeathmatchFighterComponent, TransformComponent>();
        while (fighters.MoveNext(out var uid, out var fighter, out var xform))
        {
            if (IsFighting(uid))
                (side.Team != null && fighter.Team == side.Team.ID ? _friends : _enemies).Add(_transform.GetMapCoordinates(uid, xform));
        }

        _spawns.Clear();
        if (side.Team != null)
        {
            var bases = EntityQueryEnumerator<GunDeathmatchBasePointComponent, TransformComponent>();
            while (bases.MoveNext(out var uid, out var place, out var xform))
            {
                if (xform.MapID == rule.Arena && place.Base == side.Base)
                    AddSpawn(rule, uid, xform);
            }
        }

        if (_spawns.Count > 0)
            return PickSpawn(rule);

        var points = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (points.MoveNext(out var uid, out var spawn, out var xform))
        {
            if (xform.MapID != rule.Arena || spawn.SpawnType is not (SpawnPointType.LateJoin or SpawnPointType.Job))
                continue;

            AddSpawn(rule, uid, xform);
        }

        if (_spawns.Count > 0)
            return PickSpawn(rule);

        Log.Error("The arena has no spawn points");
        return null;
    }

    private void AddSpawn(GunDeathmatchRuleComponent rule, EntityUid uid, TransformComponent xform)
    {
        var position = _transform.GetMapCoordinates(uid, xform);
        var distance = float.MaxValue;
        var seen = false;
        foreach (var enemy in _enemies)
        {
            if (enemy.MapId != position.MapId)
                continue;

            distance = MathF.Min(distance, (enemy.Position - position.Position).Length());
            seen |= _examine.InRangeUnOccluded(position, enemy, rule.SpawnSightRange, null);
        }

        // Whoever appears on a vest would get it for free.
        var taken = _friends.Any(friend => friend.InRange(position, FriendClearance)) || HasPickup(xform.Coordinates);
        _spawns.Add((xform.Coordinates, seen, taken, distance));
    }

    private EntityCoordinates PickSpawn(GunDeathmatchRuleComponent rule)
    {
        _random.Shuffle(_spawns);
        var best = _spawns
            .OrderBy(spawn => spawn.Seen)
            .ThenBy(spawn => spawn.Taken)
            .ThenByDescending(spawn => spawn.Distance)
            .Take(rule.SpawnChoices)
            .ToList();
        return _random.Pick(best).Point;
    }

    private bool IsFighting(EntityUid body)
    {
        return Exists(body) && !_mobState.IsDead(body) && HasComp<GunDeathmatchFighterComponent>(body);
    }

    private bool IsPresent(GunDeathmatchContestant contestant)
    {
        return contestant.Bot != null || _player.TryGetSessionById(contestant.Id, out var session) && session.Status == SessionStatus.InGame;
    }

    private void UpdateRespawns(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        foreach (var contestant in match.Comp1.Contestants.Values.ToList())
        {
            if (contestant.RespawnAt is not { } time || time > Timing.CurTime)
                continue;

            contestant.RespawnAt = null;
            if (contestant.Bot != null)
                SpawnBot(match, contestant);
            else if (_player.TryGetSessionById(contestant.Id, out var session)
                && session.Status == SessionStatus.InGame
                && _station.GetStations().FirstOrDefault() is { Owner.Valid: true } station)
                _ticker.MakeJoinGame(session, station, silent: true);
        }
    }

    /// <summary>
    /// Takes the bodies of those who left off the arena, and brings back everyone who has none.
    /// </summary>
    private void UpdatePresence(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        foreach (var contestant in match.Comp1.Contestants.Values)
        {
            if (contestant.Bot != null)
                continue;

            if (!IsPresent(contestant))
            {
                contestant.RespawnAt = null;
                if (contestant.Body is { } left && IsFighting(left))
                    RemoveLeft(match.Comp1, left, contestant);

                continue;
            }

            if (contestant.RespawnAt == null
                && !(_mind.TryGetMind(contestant.Id, out var mind) && mind.Value.Comp.OwnedEntity is { } owned && IsFighting(owned)))
                contestant.RespawnAt = Timing.CurTime + match.Comp1.RespawnDelay;
        }

        UpdatePlaces(match);
        UpdateLeader(match);
    }

    // Leaving in the middle of a fight does not take the kill away from the enemy.
    private void RemoveLeft(GunDeathmatchRuleComponent rule, EntityUid body, GunDeathmatchContestant contestant)
    {
        if (TryComp<GunDeathmatchBodyComponent>(body, out var state))
        {
            ForgetHits(state, rule);
            if (FindKiller(rule, state.Hits, contestant.Id) != null)
            {
                _mobState.ChangeMobState(body, MobState.Dead);
                return;
            }
        }

        QueueDel(body);
    }

    // There is nothing to come back to as a ghost, so leaving the body is a death like any other and the next life starts as usual.
    private void OnGhostAttempt(GhostAttemptHandleEvent args)
    {
        if (args.Handled
            || args.Mind.OwnedEntity is not { } body
            || !HasComp<GunDeathmatchBodyComponent>(body)
            || !TryGetMatch(out var match)
            || match.Value.Comp1.Winner != null)
            return;

        args.Handled = true;
        if (_mobState.IsDead(body))
            return;

        _mobState.ChangeMobState(body, MobState.Dead);
        args.Result = true;
    }
}
