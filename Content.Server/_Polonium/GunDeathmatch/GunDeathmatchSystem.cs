using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server._Polonium.Voting;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.RoundEnd;
using Content.Server.Voting;
using Content.Server.Voting.Managers;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.CCVar;
using Content.Shared.Damage.Systems;
using Content.Server.Destructible;
using Content.Shared.Fluids.Components;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Prototypes;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Station.Systems;
using Content.Shared.Voting;
using Robust.Server.Audio;
using Robust.Server.GameStates;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Runs a Gun Deathmatch match, see <see cref="GunDeathmatchRuleComponent"/>. This part starts and ends it and keeps the players in it.
/// </summary>
public sealed partial class GunDeathmatchSystem : SharedGunDeathmatchSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IVoteManager _vote = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private PvsOverrideSystem _pvs = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private SharedGodmodeSystem _godmode = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;

    private static readonly TimeSpan UpkeepInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The vote has to end before the lobby starts.
    /// </summary>
    private static readonly TimeSpan VoteMargin = TimeSpan.FromSeconds(5);

    /// <summary>
    /// What the players have voted to play again.
    /// </summary>
    private ProtoId<GamePresetPrototype>? _rematch;

    private readonly HashSet<EntProtoId> _lastWeapons = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunDeathmatchRuleComponent, GameRuleStartedEvent>(OnStarted);
        SubscribeLocalEvent<GunDeathmatchRuleComponent, GameRuleEndedEvent>(OnEnded);
        SubscribeLocalEvent<GunDeathmatchMatchComponent, ComponentStartup>(OnMatchStartup);
        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEndText);
        SubscribeLocalEvent<AutomaticVoteAttemptEvent>(OnAutomaticVote);

        InitializeSpawning();
        InitializeDamage();
        InitializeArsenal();
        InitializeVests();
    }

    private void OnMatchStartup(Entity<GunDeathmatchMatchComponent> ent, ref ComponentStartup args)
    {
        _pvs.AddGlobalOverride(ent);
    }

    private void OnStarted(Entity<GunDeathmatchRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        _rematch = null;
        ent.Comp.Places = GetPlaces(ent.Comp);

        // On a station it would take everybody's things away and make the walls unbreakable.
        if (ent.Comp.Places == 0)
        {
            _chat.SendAdminAlert(Loc.GetString("gun-deathmatch-admin-no-arena"));
            _ticker.EndGameRule(ent.Owner);
            return;
        }

        if (!TryComp<GunDeathmatchMatchComponent>(ent, out var match))
            return;

        match.EndTime = Timing.CurTime + ent.Comp.Duration;
        StartTeams(ent.Comp);
        DrawWeapons(ent.Comp, match);
        Dirty(ent, match);
        ShowTeams((ent, ent.Comp, match));

        foreach (var station in _station.GetStations())
        {
            if (_station.GetLargestGrid(station.AsNullable()) is not { } grid)
                continue;

            ent.Comp.Arena = Transform(grid).MapID;
            PrepareArena(ent.Comp.Arena);
            break;
        }
    }

    /// <summary>
    /// Draws a weapon for every level. Those of the last match stay out where there is something else to choose.
    /// </summary>
    private void DrawWeapons(GunDeathmatchRuleComponent rule, GunDeathmatchMatchComponent match)
    {
        var steps = GetLadder(match).Steps;
        match.Weapons = steps.Select(step => Draw(step.Weapons, weapon => _lastWeapons.Contains(weapon))).ToList();

        for (var i = 0; i < steps.Count && rule.Sides.Count > 0; i++)
        {
            var set = steps[i].TeamWeapons.Count > 0 ? Draw(steps[i].TeamWeapons, weapons => weapons.Values.Any(_lastWeapons.Contains)) : null;
            foreach (var side in rule.Sides)
            {
                side.Weapons.Add(set?.GetValueOrDefault(side.Team!.ID, match.Weapons[i]) ?? match.Weapons[i]);
            }
        }

        _lastWeapons.Clear();
        _lastWeapons.UnionWith(rule.Sides.Count > 0 ? rule.Sides.SelectMany(side => side.Weapons) : match.Weapons);
    }

    private T Draw<T>(List<T> choices, Func<T, bool> stale)
    {
        var fresh = choices.Where(choice => !stale(choice)).ToList();
        return _random.Pick(fresh.Count > 0 ? fresh : choices);
    }

    /// <summary>
    /// Only an admin can take the rule away before the lobby. Whoever is on the arena goes back to an ordinary round.
    /// </summary>
    private void OnEnded(Entity<GunDeathmatchRuleComponent> ent, ref GameRuleEndedEvent args)
    {
        RemComp<GunDeathmatchMatchComponent>(ent);
        RemoveAll<GunDeathmatchFighterComponent>();
        RemoveAll<GunDeathmatchLitterComponent>();

        var pickups = EntityQueryEnumerator<GunDeathmatchPickupComponent>();
        while (pickups.MoveNext(out var uid, out _))
        {
            QueueDel(uid);
        }
    }

    private void RemoveAll<T>() where T : IComponent
    {
        var query = EntityQueryEnumerator<T>();
        while (query.MoveNext(out var uid, out _))
        {
            RemCompDeferred<T>(uid);
        }
    }

    private void PrepareArena(MapId arena)
    {
        // The arena is still paused when the match starts, and an ordinary query would skip all of it.
        // Without this rockets leave the players fighting in the dark among the rubble.
        var query = AllEntityQuery<DestructibleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == arena && xform.Anchored)
                _godmode.EnableGodmode(uid);
        }

        // The floor drains would swallow the blood in a couple of seconds.
        var drains = AllEntityQuery<DrainComponent, TransformComponent>();
        while (drains.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == arena)
                RemCompDeferred<DrainComponent>(uid);
        }
    }

    /// <summary>
    /// The match being played, if there is one. It stays the same after somebody has won, until the lobby.
    /// </summary>
    private bool TryGetMatch([NotNullWhen(true)] out Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent>? match)
    {
        var query = EntityQueryEnumerator<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent, ActiveGameRuleComponent>();
        if (query.MoveNext(out var uid, out var rule, out var shown, out _))
        {
            match = (uid, rule, shown);
            return true;
        }

        match = null;
        return false;
    }

    private GunDeathmatchLadderPrototype GetLadder(GunDeathmatchMatchComponent match)
    {
        return _proto.Index(match.Ladder);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!TryGetMatch(out var match))
            return;

        UpdateArsenal(match.Value);

        if (match.Value.Comp1.Winner == null)
            UpdateRespawns(match.Value);

        if (Timing.CurTime < match.Value.Comp1.NextUpkeep)
            return;

        match.Value.Comp1.NextUpkeep = Timing.CurTime + UpkeepInterval;
        UpdateLitter(match.Value);
        ForgetBlasts();

        if (match.Value.Comp1.Winner != null)
            return;

        UpdateBots(match.Value);
        UpdatePresence(match.Value);
        UpdateTeams(match.Value);
        UpdateVests(match.Value.Comp1);

        if (Timing.CurTime >= match.Value.Comp2.EndTime
            && GetStandings(match.Value).OrderByDescending(IsPresent).FirstOrDefault() is { } best)
            Win(match.Value, best.Side);
    }

    private static IOrderedEnumerable<GunDeathmatchContestant> GetStandings(GunDeathmatchRuleComponent rule)
    {
        return rule.Contestants.Values
            .OrderByDescending(contestant => contestant.Level)
            .ThenByDescending(contestant => contestant.Points)
            .ThenByDescending(contestant => contestant.Kills);
    }

    private string GetName(GunDeathmatchRuleComponent rule, GunDeathmatchSide side)
    {
        return side.Team != null ? Loc.GetString(side.Team.Name) : rule.Contestants.Values.First(contestant => contestant.Side == side).Name;
    }

    private void Win(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match, GunDeathmatchSide winner)
    {
        if (match.Comp1.Winner != null)
            return;

        match.Comp1.Winner = winner;
        Announce(Loc.GetString("gun-deathmatch-announce-winner", ("player", GetName(match.Comp1, winner))), match.Comp1.VictorySound);
        _roundEnd.EndRound(match.Comp1.RestartDelay);
        AskForRematch(match.Comp1.RestartDelay - VoteMargin);
    }

    private void AskForRematch(TimeSpan duration)
    {
        if (_ticker.CurrentPreset is not { } preset || duration <= TimeSpan.Zero)
            return;

        var options = new VoteOptions
        {
            Title = Loc.GetString("gun-deathmatch-rematch-title"),
            VoteType = StandardVoteType.Preset,
            Duration = duration,
            Options =
            [
                (Loc.GetString("gun-deathmatch-rematch-yes"), true),
                (Loc.GetString("gun-deathmatch-rematch-no"), false),
            ],
        };
        options.SetInitiatorOrServer(null);

        _vote.CreateVote(options).OnFinished += (_, args) =>
        {
            // An admin may have picked something else in the meantime.
            if (args.Winner is not bool again || _ticker.Preset?.ID != preset.ID)
                return;

            _rematch = again ? preset.ID : null;
            if (again)
                _ticker.SetGamePreset(preset.ID, resetDelay: 1);
            else
                _ticker.SetGamePreset(_cfg.GetCVar(CCVars.GameLobbyDefaultPreset));
        };
    }

    private void OnAutomaticVote(ref AutomaticVoteAttemptEvent args)
    {
        if (args.Type != StandardVoteType.Preset)
            return;

        // An admin may have changed the mode since, and the answer only counts for one lobby.
        if (_rematch is { } preset && _ticker.Preset?.ID == preset.Id)
            args.Cancelled = true;

        _rematch = null;
    }

    /// <summary>
    /// Everyone but those who are still in the lobby.
    /// </summary>
    private static Filter GetAudience()
    {
        return Filter.Broadcast().RemoveWhere(session => session.AttachedEntity == null);
    }

    private void Announce(string text, SoundSpecifier? sound)
    {
        var audience = GetAudience();
        RaiseNetworkEvent(new GunDeathmatchAnnouncementEvent(text), audience);
        _audio.PlayGlobal(sound, audience, true);
    }

    private void SendTo(NetUserId player, EntityEventArgs message, SoundSpecifier? sound = null)
    {
        if (!_player.TryGetSessionById(player, out var session) || session.Status != SessionStatus.InGame)
            return;

        RaiseNetworkEvent(message, session);
        _audio.PlayGlobal(sound, session);
    }

    private void OnRoundEndText(ref RoundEndTextAppendEvent args)
    {
        var query = EntityQueryEnumerator<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent>();
        while (query.MoveNext(out var rule, out var match))
        {
            AppendResults(rule, GetLadder(match), ref args);
        }
    }

    private void AppendResults(GunDeathmatchRuleComponent rule, GunDeathmatchLadderPrototype ladder, ref RoundEndTextAppendEvent args)
    {
        if (rule.Contestants.Count == 0)
            return;

        if (rule.Winner is { } winner)
        {
            args.AddLine(Loc.GetString("gun-deathmatch-results-winner", ("player", Escape(GetName(rule, winner)))));
            args.AddLine("");
        }

        if (rule.Sides.Count > 0)
        {
            AppendTeams(rule, ref args);
            AppendTitle(rule, "gun-deathmatch-results-title-knife-team", contestant => contestant.KnifeKills, ref args);
            AppendTitle(rule, "gun-deathmatch-results-title-assists", contestant => contestant.Assists, ref args);
            return;
        }

        var place = 0;
        foreach (var contestant in GetStandings(rule).OrderByDescending(contestant => contestant.Side == rule.Winner))
        {
            place++;
            args.AddLine(Loc.GetString(contestant.Side == rule.Winner ? "gun-deathmatch-results-first" : "gun-deathmatch-results-line",
                ("place", place),
                ("player", Escape(contestant.Name)),
                ("level", contestant.Level),
                ("kills", contestant.Kills),
                ("deaths", contestant.Deaths),
                ("missing", GetMissingKills(rule, ladder, contestant))));
        }

        args.AddLine("");
        AppendTitle(rule, "gun-deathmatch-results-title-leaders", contestant => contestant.LeaderKills, ref args);
        AppendTitle(rule, "gun-deathmatch-results-title-knife", contestant => contestant.KnifeKills, ref args);
        AppendTitle(rule, "gun-deathmatch-results-title-assists", contestant => contestant.Assists, ref args);
    }

    /// <summary>
    /// How many ordinary kills the player still needed to win.
    /// </summary>
    private static int GetMissingKills(GunDeathmatchRuleComponent rule, GunDeathmatchLadderPrototype ladder, GunDeathmatchContestant contestant)
    {
        var points = -contestant.Points;
        for (var level = contestant.Level; level < ladder.LastLevel; level++)
        {
            points += ladder.GetStep(level).Cost;
        }

        return (int) Math.Ceiling(Math.Max(points, 0) / (float) rule.KillPoints) + 1;
    }

    private void AppendTitle(GunDeathmatchRuleComponent rule, string title, Func<GunDeathmatchContestant, int> score, ref RoundEndTextAppendEvent args)
    {
        var best = rule.Contestants.Values.Max(score);
        if (best == 0)
            return;

        var names = rule.Contestants.Values.Where(contestant => score(contestant) == best).Select(contestant => Escape(contestant.Name));
        args.AddLine(Loc.GetString(title, ("players", string.Join(", ", names)), ("count", best)));
    }

    private static string Escape(string text)
    {
        return FormattedMessage.EscapeText(text);
    }
}
