using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Mind;
using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared._Polonium.Objectives;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Random.Helpers;
using Content.Shared.Roles.Jobs;
using Content.Shared.Silicons.StationAi;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Conditions of the objectives shared by an infiltration team.
/// </summary>
public sealed partial class InfiltratorObjectiveSystem : EntitySystem
{
    [Dependency] private InfiltratorRuleSystem _rule = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private TargetObjectiveSystem _target = default!;

    private const float Megajoule = 1_000_000f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorObjectiveComponent, GetStealCarriersEvent>(OnGetCarriers);
        SubscribeLocalEvent<InfiltratorObjectiveComponent, ObjectiveGetProgressEvent>(OnGetTeamProgress,
            after: [typeof(StealConditionSystem), typeof(KillPersonConditionSystem)]);

        SubscribeLocalEvent<InfiltratorHijackConditionComponent, ObjectiveAssignedEvent>(OnHijackAssigned);
        SubscribeLocalEvent<AiHijackedEvent>(OnAiHijacked);

        SubscribeLocalEvent<InfiltratorEnergyConditionComponent, ObjectiveAssignedEvent>(OnEnergyAssigned);
        SubscribeLocalEvent<InfiltratorEnergyConditionComponent, ObjectiveAfterAssignEvent>(OnEnergyAfterAssign);

        SubscribeLocalEvent<InfiltratorKidnapConditionComponent, ObjectiveAssignedEvent>(OnKidnapAssigned);
    }

    /// <summary>
    /// Ties a new objective to its team and delivers the equipment for it.
    /// </summary>
    public void Setup(EntityUid uid, EntityUid rule, EntityUid? baseMap)
    {
        if (!TryComp<InfiltratorObjectiveComponent>(uid, out var comp))
        {
            Log.Error($"{ToPrettyString(uid)} was given to an infiltration team without {nameof(InfiltratorObjectiveComponent)}");
            return;
        }

        comp.Rule = rule;
        if (comp.Equipment is not { } equipment)
            return;

        var query = EntityQueryEnumerator<InfiltratorDeliveryPointComponent, TransformComponent>();
        while (query.MoveNext(out _, out var xform))
        {
            if (xform.MapUid != baseMap)
                continue;

            Deliver(equipment, xform.Coordinates, rule);
            return;
        }

        // The base may be gone, for example when an admin starts the rule by hand on another map.
        foreach (var agent in _rule.GetAgents(rule))
        {
            Deliver(equipment, Transform(agent).Coordinates, rule);
            return;
        }
    }

    private void Deliver(EntProtoId equipment, EntityCoordinates coordinates, EntityUid rule)
    {
        EnsureComp<InfiltratorEquipmentComponent>(Spawn(equipment, coordinates)).Rule = rule;
    }

    /// <summary>
    /// Whether the work of a piece of equipment counts for a team. The one spawned by an admin works for everybody.
    /// </summary>
    private bool WorksFor(EntityUid equipment, EntityUid? rule)
    {
        return rule != null && (!TryComp<InfiltratorEquipmentComponent>(equipment, out var comp) || comp.Rule == rule);
    }

    /// <summary>
    /// Completes an objective for good.
    /// </summary>
    public void Complete(Entity<InfiltratorObjectiveComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp) || ent.Comp.Frozen != null)
            return;

        ent.Comp.Frozen = 1f;
        if (ent.Comp.CompletedMessage is { } message && TryComp<InfiltratorRuleComponent>(ent.Comp.Rule, out var rule))
            _rule.Announce((ent.Comp.Rule.Value, rule), Loc.GetString(message));
    }

    /// <summary>
    /// Makes the current progress of an objective final.
    /// </summary>
    public void Freeze(Entity<InfiltratorObjectiveComponent?> ent, float progress)
    {
        if (Resolve(ent, ref ent.Comp))
            ent.Comp.Frozen ??= progress;
    }

    public bool IsFrozen(Entity<InfiltratorObjectiveComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) && ent.Comp.Frozen != null;
    }

    private void OnGetCarriers(Entity<InfiltratorObjectiveComponent> ent, ref GetStealCarriersEvent args)
    {
        if (ent.Comp.Rule is { } rule)
            args.Carriers = _rule.GetAgents(rule).ToList();
    }

    private void OnGetTeamProgress(Entity<InfiltratorObjectiveComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (ent.Comp.Frozen is { } frozen)
        {
            args.Progress = frozen;
            return;
        }

        if (HasComp<InfiltratorHijackConditionComponent>(ent))
            args.Progress = 0f;
        else if (TryComp<InfiltratorEnergyConditionComponent>(ent, out var energy))
            args.Progress = energy.Energy > 0f ? Math.Clamp(energy.Drained / energy.Energy, 0f, 1f) : 0f;
        else if (TryComp<InfiltratorKidnapConditionComponent>(ent, out var kidnap))
            args.Progress = kidnap.Progress;
        else if (TryComp<StealConditionComponent>(ent, out var steal))
            args.Progress = MathF.Max(args.Progress ?? 0f, GetStashedProgress(ent, steal));
    }

    /// <summary>
    /// The loot does not have to be in someone's pocket, leaving it in the base or on the cruiser is enough.
    /// </summary>
    private float GetStashedProgress(Entity<InfiltratorObjectiveComponent> ent, StealConditionComponent steal)
    {
        if (!TryComp<InfiltratorRuleComponent>(ent.Comp.Rule, out var rule))
            return 0f;

        var count = 0;
        var query = EntityQueryEnumerator<StealTargetComponent, TransformComponent>();
        while (query.MoveNext(out _, out var target, out var xform))
        {
            if (target.StealGroup.Contains(steal.StealGroup)
                && xform.GridUid is { } grid
                && (grid == rule.Shuttle || xform.MapUid == rule.BaseMap))
            {
                count++;
            }
        }

        return Math.Clamp(count / (float) Math.Max(1, steal.CollectionSize), 0f, 1f);
    }

    #region AI hijack

    private void OnHijackAssigned(Entity<InfiltratorHijackConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        args.Cancelled |= FindAiCore() == null;
    }

    private void OnAiHijacked(ref AiHijackedEvent args)
    {
        var query = EntityQueryEnumerator<InfiltratorHijackConditionComponent, InfiltratorObjectiveComponent>();
        while (query.MoveNext(out var uid, out _, out var objective))
        {
            if (WorksFor(args.Device, objective.Rule))
                Complete((uid, objective));
        }
    }

    /// <summary>
    /// Finds a core with a living player inside.
    /// </summary>
    private EntityUid? FindAiCore()
    {
        var query = EntityQueryEnumerator<StationAiCoreComponent>();
        while (query.MoveNext(out var uid, out var core))
        {
            if (_stationAi.TryGetHeld((uid, core), out var held)
                && !_mobState.IsDead(held.Value)
                && _mind.TryGetMind(held.Value, out _, out _))
            {
                return uid;
            }
        }

        return null;
    }

    #endregion

    #region Energy

    private void OnEnergyAssigned(Entity<InfiltratorEnergyConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        // Whole megajoules look better in the objective.
        ent.Comp.Energy = MathF.Round(_random.NextFloat(ent.Comp.MinEnergy, ent.Comp.MaxEnergy) / Megajoule) * Megajoule;
    }

    private void OnEnergyAfterAssign(Entity<InfiltratorEnergyConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Title, ("energy", (int) (ent.Comp.Energy / Megajoule))), args.Meta);
    }

    /// <summary>
    /// Counts energy drained by a sink towards the objective of its team.
    /// </summary>
    /// <returns>False if the team does not need more energy.</returns>
    public bool AddEnergy(EntityUid sink, float energy)
    {
        var query = EntityQueryEnumerator<InfiltratorEnergyConditionComponent, InfiltratorObjectiveComponent>();
        while (query.MoveNext(out var uid, out var condition, out var objective))
        {
            if (!WorksFor(sink, objective.Rule) || objective.Frozen != null)
                continue;

            condition.Drained += energy;
            if (condition.Drained < condition.Energy)
                return true;

            Complete((uid, objective));
            return false;
        }

        return false;
    }

    /// <summary>
    /// Whether the team of a sink still needs energy.
    /// </summary>
    public bool TryGetEnergy(EntityUid sink, out float drained, out float needed)
    {
        var query = EntityQueryEnumerator<InfiltratorEnergyConditionComponent, InfiltratorObjectiveComponent>();
        while (query.MoveNext(out _, out var condition, out var objective))
        {
            if (!WorksFor(sink, objective.Rule) || objective.Frozen != null)
                continue;

            drained = condition.Drained;
            needed = condition.Energy;
            return true;
        }

        drained = 0f;
        needed = 0f;
        return false;
    }

    #endregion

    #region Kidnapping

    private void OnKidnapAssigned(Entity<InfiltratorKidnapConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        args.Cancelled |= !TryPickKidnapTarget(ent, args.MindId, null);
    }

    private bool TryPickKidnapTarget(Entity<InfiltratorKidnapConditionComponent> ent, EntityUid agentMind, EntityUid? previous)
    {
        if (!TryComp<PickRandomPersonComponent>(ent, out var pick))
        {
            Log.Error($"{ToPrettyString(ent)} has no {nameof(PickRandomPersonComponent)} to pick the target with");
            return false;
        }

        var minds = _mind.GetAliveHumans(agentMind);
        _mind.FilterMinds(minds, pick.Conditions);

        var weights = new Dictionary<Entity<MindComponent>, float>();
        foreach (var mind in minds)
        {
            if (mind.Owner == previous
                || mind.Comp.OwnedEntity is not { } body
                || HasComp<InfiltratorComponent>(body)
                || HasComp<CryostorageContainedComponent>(body)
                || mind.Comp.UserId is not { } user
                || !_player.TryGetSessionById(user, out _))
            {
                continue;
            }

            var weight = 1f;
            if (_jobs.MindTryGetJobId(mind, out var job) && job != null)
            {
                foreach (var (department, departmentWeight) in ent.Comp.DepartmentWeights)
                {
                    if (ProtoMan.Index(department).Roles.Contains(job.Value))
                        weight = MathF.Max(weight, departmentWeight);
                }
            }

            weights[mind] = weight;
        }

        if (weights.Count == 0)
            return false;

        var picked = _random.Pick(weights);
        _target.SetTarget(ent, picked);
        ent.Comp.Body = picked.Comp.OwnedEntity;
        ent.Comp.Progress = 0f;
        return true;
    }

    /// <summary>
    /// Finds the unfinished kidnapping of a team and the body it is about. A target who is gone for good is replaced.
    /// </summary>
    public bool TryGetKidnapping(Entity<InfiltratorRuleComponent> rule, out EntityUid objective, [NotNullWhen(true)] out EntityUid? body)
    {
        body = null;
        objective = default;
        foreach (var uid in rule.Comp.Objectives)
        {
            if (!TryComp<InfiltratorKidnapConditionComponent>(uid, out var kidnap) || IsFrozen(uid))
                continue;

            objective = uid;
            UpdateKidnapBody((uid, kidnap));
            if (kidnap.Body == null)
                ReplaceKidnapTarget(rule, (uid, kidnap));

            body = kidnap.Body;
            return body != null;
        }

        return false;
    }

    public void SetKidnapProgress(Entity<InfiltratorKidnapConditionComponent?> ent, float progress)
    {
        if (Resolve(ent, ref ent.Comp))
            ent.Comp.Progress = Math.Clamp(progress, 0f, 1f);
    }

    private void UpdateKidnapBody(Entity<InfiltratorKidnapConditionComponent> ent)
    {
        // The mind follows its owner into a clone or an extracted brain, but a ghost is not somebody to kidnap.
        if (_target.GetTarget(ent, out var target)
            && TryComp<MindComponent>(target, out var mind)
            && mind.OwnedEntity is { } current
            && !HasComp<GhostComponent>(current))
        {
            ent.Comp.Body = current;
        }

        if (ent.Comp.Body is { } body && (TerminatingOrDeleted(body) || HasComp<CryostorageContainedComponent>(body)))
            ent.Comp.Body = null;
    }

    private void ReplaceKidnapTarget(Entity<InfiltratorRuleComponent> rule, Entity<InfiltratorKidnapConditionComponent> ent)
    {
        var old = Name(ent);
        _target.GetTarget(ent, out var previous);
        var anyone = false;
        foreach (var agent in _rule.GetLivingAgents(rule))
        {
            if (!_mind.TryGetMind(agent, out var mindId, out var mind))
                continue;

            anyone = true;
            if (!TryPickKidnapTarget(ent, mindId, previous))
                continue;

            var ev = new ObjectiveAfterAssignEvent(mindId, mind, Comp<ObjectiveComponent>(ent), MetaData(ent));
            RaiseLocalEvent(ent, ref ev);
            _rule.Announce(rule, Loc.GetString("infiltrator-kidnap-new-target", ("objective", Name(ent))));
            Log.Info($"The target of \"{old}\" is gone, the team got \"{Name(ent)}\" instead");
            return;
        }

        // A dead team gets no new orders and no credit for the old ones.
        if (!anyone)
            return;

        // There is nobody left to kidnap and it is not the team's fault.
        Freeze(ent.Owner, 1f);
        _rule.Announce(rule, Loc.GetString("infiltrator-kidnap-nobody-left"));
    }

    #endregion

    /// <summary>
    /// Where the thing or the person an objective is about is right now.
    /// </summary>
    public bool TryGetLocation(EntityUid objective, EntityUid agent, out EntityCoordinates coordinates)
    {
        coordinates = default;
        if (IsFrozen(objective))
            return false;

        EntityUid? uid = null;
        if (HasComp<InfiltratorHijackConditionComponent>(objective))
            uid = FindAiCore();
        else if (TryComp<InfiltratorKidnapConditionComponent>(objective, out var kidnap))
            uid = kidnap.Body;
        else if (TryComp<StealConditionComponent>(objective, out var steal))
            uid = FindLoot(steal, agent);
        else if (HasComp<TargetObjectiveComponent>(objective) && _target.GetTarget(objective, out var target))
            uid = CompOrNull<MindComponent>(target)?.OwnedEntity;

        if (uid == null || TerminatingOrDeleted(uid))
            return false;

        coordinates = Transform(uid.Value).Coordinates;
        return true;
    }

    /// <summary>
    /// Whether the locator can look for the target of an objective.
    /// </summary>
    public bool IsLocatable(EntityUid objective)
    {
        return Exists(objective)
            && !IsFrozen(objective)
            && (HasComp<InfiltratorHijackConditionComponent>(objective)
                || HasComp<StealConditionComponent>(objective)
                || HasComp<TargetObjectiveComponent>(objective));
    }

    private EntityUid? FindLoot(StealConditionComponent steal, EntityUid agent)
    {
        var map = Transform(agent).MapUid;
        EntityUid? found = null;
        var query = EntityQueryEnumerator<StealTargetComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var target, out var xform))
        {
            if (!target.StealGroup.Contains(steal.StealGroup))
                continue;

            if (xform.MapUid == map)
                return uid;

            found ??= uid;
        }

        return found;
    }
}
