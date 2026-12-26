using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Mind;
using Content.Server.Objectives.Components;
using Content.Server.Radio.EntitySystems;
using Content.Server.RoundEnd;
using Content.Server.Shuttles.Systems;
using Content.Server.Store.Systems;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Antag;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Implants;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Systems;
using Content.Shared.Random.Helpers;
using Content.Shared.Shuttles.Components;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Runs a Syndicate infiltration team: equips its members, gives out the shared objectives and judges the mission.
/// </summary>
public sealed partial class InfiltratorRuleSystem : GameRuleSystem<InfiltratorRuleComponent>
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private InfiltratorCaptiveSystem _captives = default!;
    [Dependency] private InfiltratorObjectiveSystem _teamObjectives = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedObjectivesSystem _objectives = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private StoreSystem _store = default!;

    private const int MinorObjectiveAttempts = 10;

    private static readonly ProtoId<CurrencyPrototype> Telecrystal = "Telecrystal";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorRuleComponent, RuleLoadedGridsEvent>(OnLoadedGrids);
        SubscribeLocalEvent<InfiltratorRuleComponent, AfterAntagEntitySelectedEvent>(OnAgentSelected);
    }

    private void OnLoadedGrids(Entity<InfiltratorRuleComponent> ent, ref RuleLoadedGridsEvent args)
    {
        ent.Comp.BaseMap = _map.GetMapOrInvalid(args.Map);
        foreach (var grid in args.Grids)
        {
            if (HasComp<InfiltratorShuttleComponent>(grid))
            {
                ent.Comp.Shuttle = grid;
                // The Syndicate channel shows it as the sender, so it cannot keep the English name from the map file.
                _metaData.SetEntityName(grid, Loc.GetString("infiltrator-shuttle-name"));
            }
            else
            {
                ent.Comp.BaseGrid ??= grid;
                _metaData.SetEntityName(grid, Loc.GetString("infiltrator-base-name"));
            }
        }

        // The shuttle console lists its destinations by the name of the map.
        if (ent.Comp.BaseMap is { Valid: true } map)
            _metaData.SetEntityName(map, Loc.GetString("infiltrator-base-name"));

        // Map files do not keep grids docked.
        if (ent.Comp.Shuttle is { } shuttle && ent.Comp.BaseGrid is { } baseGrid)
            _shuttle.TryFTLDock(shuttle, Comp<ShuttleComponent>(shuttle), baseGrid);
    }

    private void OnAgentSelected(Entity<InfiltratorRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        var agent = args.EntityUid;
        EnsureComp<InfiltratorComponent>(agent).Rule = ent;
        EnsureComp<InfiltratorLocatorComponent>(agent);

        ent.Comp.Store ??= Spawn(ent.Comp.StorePrototype, MapCoordinates.Nullspace);
        _store.TryAddCurrency(
            new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { [Telecrystal] = ent.Comp.TelecrystalsPerAgent },
            ent.Comp.Store.Value);

        if (_implants.AddImplant(agent, ent.Comp.Implant) is { } implant)
        {
            var remote = EnsureComp<RemoteStoreComponent>(implant);
            _store.SetRemoteStore((implant, remote), ent.Comp.Store);
        }

        // Someone joined a team that already has its orders.
        if (ent.Comp.Objectives.Count == 0 || !_mind.TryGetMind(agent, out var mindId, out var mind))
            return;

        foreach (var objective in ent.Comp.Objectives)
        {
            _mind.AddObjective(mindId, mind, objective);
        }
    }

    protected override void ActiveTick(EntityUid uid, InfiltratorRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        if (Timing.CurTime < component.NextCheck || GameTicker.RunLevel != GameRunLevel.InRound)
            return;

        component.NextCheck = Timing.CurTime + component.CheckInterval;
        var ent = (uid, component);

        if (component.Objectives.Count == 0)
        {
            TryGiveObjectives(ent);
            return;
        }

        if (!component.Departed && IsTeamAway(ent))
            component.Departed = true;

        _captives.Check(ent);

        if (CanFinish(ent) && AllDone(ent))
            Finish(ent);
    }

    protected override void Ended(Entity<InfiltratorRuleComponent> rule, ref GameRuleEndedEvent args)
    {
        base.Ended(rule, ref args);

        // An admin can end the rule in the middle of a round.
        if (GameTicker.RunLevel == GameRunLevel.InRound)
            _captives.ReturnAll(rule);
    }

    #region Objectives

    private void TryGiveObjectives(Entity<InfiltratorRuleComponent> ent)
    {
        if (_antag.GetAntagMinds(ent.Owner).FirstOrDefault() is not { Comp: not null } leader)
            return;

        ent.Comp.ObjectivesAt ??= Timing.CurTime + ent.Comp.ObjectivesDelay;
        if (Timing.CurTime < ent.Comp.ObjectivesAt)
            return;

        var majors = new List<EntProtoId>(ent.Comp.MajorObjectives);
        RobustRandom.Shuffle(majors);
        var majorsLeft = RobustRandom.Next(ent.Comp.MinMajorObjectives, ent.Comp.MaxMajorObjectives + 1);
        foreach (var major in majors)
        {
            if (majorsLeft <= 0)
                break;

            if (TryGiveObjective(ent, leader, major))
                majorsLeft--;
        }

        var minors = RobustRandom.Next(ent.Comp.MinMinorObjectives, ent.Comp.MaxMinorObjectives + 1);
        for (var i = 0; i < minors; i++)
        {
            for (var attempt = 0; attempt < MinorObjectiveAttempts; attempt++)
            {
                if (TryGiveObjective(ent, leader, PickMinorObjective(ent.Comp)))
                    break;
            }
        }

        if (ent.Comp.Objectives.Count == 0)
        {
            // Nothing is possible yet, for example nobody is on the station. Try again later.
            ent.Comp.ObjectivesAt = Timing.CurTime + ent.Comp.ObjectivesDelay;
            return;
        }

        foreach (var agent in GetLivingAgents(ent))
        {
            _antag.SendBriefing(agent, Loc.GetString("infiltrator-objectives-received"), Color.Crimson, ent.Comp.BriefingSound);
        }
    }

    private EntProtoId PickMinorObjective(InfiltratorRuleComponent comp)
    {
        if (RobustRandom.Prob(comp.StealChance))
            return ProtoMan.Index(comp.StealObjectives).Pick(RobustRandom);

        return RobustRandom.Prob(comp.AssassinateChance) ? comp.AssassinateObjective : comp.MaroonObjective;
    }

    /// <summary>
    /// Creates an objective and gives it to every member of the team.
    /// </summary>
    public bool TryGiveObjective(Entity<InfiltratorRuleComponent> ent, Entity<MindComponent> leader, EntProtoId proto)
    {
        if (!_objectives.TryCreateObjective(leader, proto, out var objective))
            return false;

        _teamObjectives.Setup(objective.Value, ent, ent.Comp.BaseMap);
        ent.Comp.Objectives.Add(objective.Value);
        foreach (var mind in _antag.GetAntagMinds(ent.Owner))
        {
            _mind.AddObjective(mind, mind.Comp, objective.Value);
        }

        return true;
    }

    /// <summary>
    /// The current progress of a team objective, from 0 to 1.
    /// </summary>
    public float GetProgress(Entity<InfiltratorRuleComponent> ent, EntityUid objective)
    {
        foreach (var mind in _antag.GetAntagMinds(ent.Owner))
        {
            return _objectives.GetProgress(objective, mind) ?? 0f;
        }

        return 0f;
    }

    private bool IsDone(Entity<InfiltratorRuleComponent> ent, EntityUid objective)
    {
        return GetProgress(ent, objective) >= 0.999f;
    }

    /// <summary>
    /// Whether everything that can be done before the evacuation is done.
    /// </summary>
    private bool AllDone(Entity<InfiltratorRuleComponent> ent)
    {
        foreach (var objective in ent.Comp.Objectives)
        {
            if (Exists(objective) && !IsDecidedByEvacuation(objective) && !IsDone(ent, objective))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Nobody knows who stays behind until the evacuation shuttle leaves.
    /// </summary>
    private bool IsDecidedByEvacuation(EntityUid objective)
    {
        return TryComp<KillPersonConditionComponent>(objective, out var kill) && kill.RequireMaroon;
    }

    #endregion

    #region Team

    /// <summary>
    /// Members of the team who can still come home.
    /// </summary>
    public IEnumerable<EntityUid> GetLivingAgents(Entity<InfiltratorRuleComponent> ent)
    {
        foreach (var mind in _antag.GetAntagMinds(ent.Owner))
        {
            if (mind.Comp.OwnedEntity is { } body
                && HasComp<InfiltratorComponent>(body)
                && !HasComp<CryostorageContainedComponent>(body)
                && !_mobState.IsDead(body))
            {
                yield return body;
            }
        }
    }

    /// <summary>
    /// Bodies of the whole team, dead or alive.
    /// </summary>
    public IEnumerable<EntityUid> GetAgents(EntityUid rule)
    {
        var query = EntityQueryEnumerator<InfiltratorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Rule == rule)
                yield return uid;
        }
    }

    public bool TryGetRule(EntityUid agent, out Entity<InfiltratorRuleComponent> rule)
    {
        rule = default;
        if (!TryComp<InfiltratorComponent>(agent, out var infiltrator)
            || !TryComp<InfiltratorRuleComponent>(infiltrator.Rule, out var comp))
        {
            return false;
        }

        rule = (infiltrator.Rule.Value, comp);
        return true;
    }

    private bool IsTeamAway(Entity<InfiltratorRuleComponent> ent)
    {
        foreach (var agent in GetLivingAgents(ent))
        {
            if (Transform(agent).MapUid != ent.Comp.BaseMap)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Sends a message on the channel of the team. The cruiser is the speaker.
    /// </summary>
    public void Announce(Entity<InfiltratorRuleComponent> ent, string message)
    {
        if (ent.Comp.Shuttle is { } shuttle && !TerminatingOrDeleted(shuttle))
            _radio.SendRadioMessage(shuttle, message, ent.Comp.Channel, shuttle);
    }

    #endregion

    #region Mission end

    /// <summary>
    /// Whether the team can end its mission: everyone alive is back in the base.
    /// </summary>
    public bool CanFinish(Entity<InfiltratorRuleComponent> ent)
    {
        return !ent.Comp.Finished
            && ent.Comp.Departed
            && ent.Comp.Objectives.Count > 0
            && GetLivingAgents(ent).Any()
            && !IsTeamAway(ent);
    }

    /// <summary>
    /// Ends the mission and fixes its result.
    /// </summary>
    public void Finish(Entity<InfiltratorRuleComponent> ent)
    {
        if (!CanFinish(ent))
            return;

        foreach (var objective in ent.Comp.Objectives)
        {
            if (!Exists(objective))
                continue;

            var progress = GetProgress(ent, objective);
            if (progress >= 0.999f || !IsDecidedByEvacuation(objective))
                _teamObjectives.Freeze(objective, progress);
        }

        ent.Comp.Finished = true;
        var result = GetResult(ent);
        _adminLog.Add(LogType.EventStarted, LogImpact.High, $"Infiltrators of {ToPrettyString(ent):rule} finished their mission with the result {result}");

        foreach (var agent in GetLivingAgents(ent))
        {
            _antag.SendBriefing(agent, Loc.GetString("infiltrator-mission-finished"), Color.Crimson, ent.Comp.BriefingSound);
        }

        _roundEnd.DoRoundEndBehavior(ent.Comp.RoundEndBehavior,
            ent.Comp.EvacShuttleTime,
            ent.Comp.RoundEndTextSender,
            ent.Comp.RoundEndTextShuttleCall,
            ent.Comp.RoundEndTextAnnouncement);
    }

    public InfiltratorResult GetResult(Entity<InfiltratorRuleComponent> ent)
    {
        if (!ent.Comp.Finished && !GetLivingAgents(ent).Any())
            return InfiltratorResult.AllDead;

        var done = 0;
        var failed = 0;
        foreach (var objective in ent.Comp.Objectives)
        {
            if (!Exists(objective))
                continue;

            if (IsDone(ent, objective))
                done++;
            else
                failed++;
        }

        if (done == 0)
            return InfiltratorResult.NoneComplete;

        if (failed == 0)
            return InfiltratorResult.AllComplete;

        return failed == 1 || done > failed ? InfiltratorResult.MostComplete : InfiltratorResult.SomeComplete;
    }

    protected override void AppendRoundEndText(Entity<InfiltratorRuleComponent> rule, ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(rule, ref args);

        // Nobody took the ghost roles.
        if (!_antag.GetAntagMinds(rule.Owner).Any())
            return;

        var result = GetResult(rule);
        var key = result switch
        {
            InfiltratorResult.AllDead => "all-dead",
            InfiltratorResult.NoneComplete => "none-complete",
            InfiltratorResult.SomeComplete => "some-complete",
            InfiltratorResult.MostComplete => "most-complete",
            _ => "all-complete",
        };
        args.AddLine(Loc.GetString($"infiltrator-result-{key}"));
        args.AddLine(Loc.GetString($"infiltrator-result-{key}-desc"));
        if (rule.Comp.Comments.TryGetValue(result, out var comments))
            args.AddLine(Loc.GetString("infiltrator-result-comment", ("comment", RobustRandom.Pick(ProtoMan.Index(comments)))));

        foreach (var objective in rule.Comp.Objectives)
        {
            if (Exists(objective))
                args.AddLine(Loc.GetString("infiltrator-round-end-objective", ("done", IsDone(rule, objective)), ("objective", Name(objective))));
        }

        args.AddLine(Loc.GetString("infiltrator-list-start"));
        foreach (var (_, session, name) in _antag.GetAntagIdentifiers(rule.Owner))
        {
            args.AddLine(Loc.GetString("infiltrator-list-name-user", ("name", name), ("user", session.UserName)));
        }

        if (TryComp<StoreComponent>(rule.Comp.Store, out var store))
            args.AddLine(Loc.GetString("infiltrator-round-end-telecrystals", ("amount", store.BalanceSpent.GetValueOrDefault(Telecrystal).Int())));

        args.AddLine("");
    }

    #endregion
}
