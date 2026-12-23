using System.Diagnostics.CodeAnalysis;
using Content.Server.GameTicking;
using Content.Server.Shuttles.Systems;
using Content.Shared._Polonium.Abductors;
using Content.Shared.Antag;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Station.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Abductors;

public sealed partial class AbductorRuleSystem : GameRuleSystem<AbductorRuleComponent>
{
    [Dependency] private AbductorCuratorSystem _curator = default!;
    [Dependency] private AbductorShipSystem _ship = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Has to run first: the rule's spawn points are looked up on the map stored from this event.
        SubscribeLocalEvent<AbductorRuleComponent, RuleLoadedGridsEvent>(OnLoadedGrids, before: new[] { typeof(ServerRuleGridsSystem) });
        SubscribeLocalEvent<AbductorRuleComponent, AfterAntagEntitySelectedEvent>(OnAntagSelected);
        SubscribeLocalEvent<AbductorExperimentRecordedEvent>(OnExperimentRecorded);
        SubscribeLocalEvent<AbductorGlandPulsedEvent>(OnGlandPulsed);
        SubscribeLocalEvent<AbductorHypothesisConfirmedEvent>(OnHypothesisConfirmed);
        SubscribeLocalEvent<AbductorMindSwapEndedEvent>(OnMindSwapEnded);
        SubscribeLocalEvent<AbductorResonanceCompletedEvent>(OnResonanceCompleted);
    }

    protected override void ActiveTick(EntityUid uid, AbductorRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        if (component.Boarded || component.Ship is not { } ship || _timing.CurTime < component.NextBoardingCheck)
            return;

        component.NextBoardingCheck = _timing.CurTime + component.BoardingCheckInterval;

        var query = EntityQueryEnumerator<ActorComponent, MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var mob, out _, out var mobState, out var xform))
        {
            if (xform.GridUid != ship
                || !_mobState.IsAlive(mob, mobState)
                || HasComp<AbductorComponent>(mob)
                || HasComp<AbductorSpecimenComponent>(mob))
            {
                continue;
            }

            component.Boarded = true;
            return;
        }
    }

    protected override void AppendRoundEndText(Entity<AbductorRuleComponent> rule, ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(rule, ref args);

        var comp = rule.Comp;
        if (comp.CrewMinds.Count == 0)
            return;

        args.AddLine(Loc.GetString("abductor-verdict-title"));
        args.AddLine(Loc.GetString("abductor-verdict-register", ("experiments", comp.Experiments), ("clean", comp.CleanExperiments)));

        if (comp.Hypotheses > 0 || comp.Pulses > 0)
            args.AddLine(Loc.GetString("abductor-verdict-hypotheses", ("hypotheses", comp.Hypotheses), ("pulses", comp.Pulses)));

        if (comp.SwapsLost > 0)
            args.AddLine(Loc.GetString("abductor-verdict-swaps-lost"));
        else if (comp.SwapsIntact > 0)
            args.AddLine(Loc.GetString("abductor-verdict-swaps-intact"));

        if (comp.Resonance)
            args.AddLine(Loc.GetString("abductor-verdict-resonance"));

        var shipLost = comp.Ship is not { } ship || TerminatingOrDeleted(ship);
        var crewLost = IsCrewLost(comp);
        if (shipLost)
            args.AddLine(Loc.GetString("abductor-verdict-ship-lost"));
        else if (crewLost)
            args.AddLine(Loc.GetString("abductor-verdict-crew-lost"));
        else if (comp.Boarded)
            args.AddLine(Loc.GetString("abductor-verdict-boarded"));
        else
            args.AddLine(Loc.GetString("abductor-verdict-undisturbed"));

        args.AddLine(Loc.GetString(GetRecommendation(comp, shipLost || crewLost)));
    }

    private static LocId GetRecommendation(AbductorRuleComponent comp, bool driven)
    {
        if (comp.Experiments == 0)
            return "abductor-verdict-recommend-nothing";

        if (driven)
            return "abductor-verdict-recommend-distance";

        return comp.Hypotheses switch
        {
            0 => "abductor-verdict-recommend-continue",
            < 3 => "abductor-verdict-recommend-expand",
            _ => "abductor-verdict-recommend-permanent",
        };
    }

    private bool IsCrewLost(AbductorRuleComponent comp)
    {
        foreach (var mindId in comp.CrewMinds)
        {
            if (TryComp<MindComponent>(mindId, out var mind) && !_mind.IsCharacterDeadIc(mind))
                return false;
        }

        return true;
    }

    private bool TryGetRule(EntityUid? ship, [NotNullWhen(true)] out AbductorRuleComponent? rule)
    {
        var query = EntityQueryEnumerator<AbductorRuleComponent>();
        while (query.MoveNext(out _, out rule))
        {
            if (ship != null && rule.Ship == ship)
                return true;
        }

        rule = null;
        return false;
    }

    private void OnExperimentRecorded(ref AbductorExperimentRecordedEvent args)
    {
        if (!TryGetRule(args.Ship, out var rule))
            return;

        rule.Experiments++;
        if (args.Clean)
            rule.CleanExperiments++;
    }

    private void OnGlandPulsed(ref AbductorGlandPulsedEvent args)
    {
        if (TryGetRule(args.Ship, out var rule))
            rule.Pulses++;
    }

    private void OnHypothesisConfirmed(ref AbductorHypothesisConfirmedEvent args)
    {
        if (TryGetRule(args.Ship, out var rule))
            rule.Hypotheses++;
    }

    private void OnMindSwapEnded(ref AbductorMindSwapEndedEvent args)
    {
        if (!TryGetRule(args.Ship, out var rule))
            return;

        if (args.Intact)
            rule.SwapsIntact++;
        else
            rule.SwapsLost++;
    }

    private void OnResonanceCompleted(ref AbductorResonanceCompletedEvent args)
    {
        if (TryGetRule(args.Ship, out var rule))
            rule.Resonance = true;
    }

    private void OnLoadedGrids(Entity<AbductorRuleComponent> ent, ref RuleLoadedGridsEvent args)
    {
        if (args.Grids.Count == 0)
            return;

        ent.Comp.Ship = args.Grids[0];
        var ship = EnsureComp<AbductorShipComponent>(args.Grids[0]);

        if (!_station.TryGetRandomStation<StationEventEligibleComponent>(out var station)
            || _station.GetLargestGrid(station.Value.Owner) is not { } target)
        {
            return;
        }

        var loadedMap = args.Map;
        foreach (var grid in args.Grids)
        {
            if (!_shuttle.TryFTLProximity(grid, target))
            {
                Log.Error($"{ToPrettyString(ent)} could not place {ToPrettyString(grid)} near {ToPrettyString(target)}.");
                return;
            }

            AlignWith(grid, target);
        }

        _ship.SetStationGrid((args.Grids[0], ship), target);
        args.Map = Transform(target).MapID;
        _map.DeleteMap(loadedMap);
    }

    private void AlignWith(EntityUid grid, EntityUid target)
    {
        var center = Comp<MapGridComponent>(grid).LocalAABB.Center;
        var (position, rotation) = _transform.GetWorldPositionRotation(grid);
        var targetRotation = _transform.GetWorldRotation(target);
        var worldCenter = position + rotation.RotateVec(center);
        _transform.SetWorldPositionRotation(grid, worldCenter - targetRotation.RotateVec(center), targetRotation);
    }

    private void OnAntagSelected(Entity<AbductorRuleComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        if (!TryComp<AbductorComponent>(args.EntityUid, out var abductor))
            return;

        if (ent.Comp.Ship is { } shipUid && TryComp<AbductorShipComponent>(shipUid, out var ship))
            _ship.AddCrew((shipUid, ship), (args.EntityUid, abductor));

        if (_mind.TryGetMind(args.EntityUid, out var mindId, out _) && !ent.Comp.CrewMinds.Contains(mindId))
            ent.Comp.CrewMinds.Add(mindId);

        if (args.Session != null)
            _curator.Say(abductor.ArrivalLine, Filter.SinglePlayer(args.Session));
    }
}
