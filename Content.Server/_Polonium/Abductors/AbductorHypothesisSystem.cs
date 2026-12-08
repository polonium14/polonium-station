using System.Diagnostics.CodeAnalysis;
using Content.Server.Objectives.Systems;
using Content.Shared._Polonium.Abductors;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Objectives.Systems;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Verbs;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Abductors;

/// <summary>
/// Once the register is full, hands the ship's crew one hypothesis after another and checks them off.
/// </summary>
public sealed partial class AbductorHypothesisSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private static readonly ProtoId<AbductorCuratorLinePrototype> OpenedLine = "AbductorCuratorProgramOpened";
    private static readonly ProtoId<AbductorCuratorLinePrototype> DroppedLine = "AbductorCuratorHypothesisDropped";

    [Dependency] private AbductorGlandSystem _glands = default!;
    [Dependency] private AbductorMindSwapSystem _mindSwap = default!;
    [Dependency] private AbductorShipSystem _ship = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NumberObjectiveSystem _number = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedObjectivesSystem _objectives = default!;

    private readonly Dictionary<EntProtoId, float> _pool = new();
    private readonly HashSet<Entity<MobStateComponent>> _nearby = new();
    private readonly List<EntityUid> _expired = new();
    private readonly HashSet<EntityUid> _carriers = new();
    private readonly List<Entity<MobStateComponent>> _crew = new();
    private readonly List<EntProtoId> _candidates = new();
    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AbductorHypothesisComponent, ObjectiveGetProgressEvent>(OnGetProgress);
        SubscribeLocalEvent<AbductorResonanceConditionComponent, ObjectiveGetProgressEvent>(OnGetResonanceProgress);
        SubscribeLocalEvent<AbductorShipComponent, AbductorResonanceCompletedEvent>(OnResonanceCompleted);
        SubscribeLocalEvent<AbductorShipComponent, AbductorExperimentRecordedEvent>(OnExperiment);
        SubscribeLocalEvent<AbductorShipComponent, AbductorGlandPulsedEvent>(OnPulsed);
        SubscribeLocalEvent<AbductorShipComponent, AbductorMindsSwappedEvent>(OnSwapped);
        SubscribeLocalEvent<AbductorStatusConsoleComponent, GetVerbsEvent<Verb>>(OnConsoleVerbs);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);

        BuildPool();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;

        var query = EntityQueryEnumerator<AbductorResearchProgramComponent, AbductorShipComponent>();
        while (query.MoveNext(out var uid, out var program, out var ship))
        {
            if (program.NextAt is { } at && now >= at)
                Issue((uid, ship), program);

            if (program.Pulsed.Count > 0
                && TryGetCondition<AbductorPulseConditionComponent>(program, out var condition)
                && ForgetExpiredPulses(program, condition, now))
            {
                Advance((uid, ship), program, program.Pulsed.Count, condition.Specimens);
            }
        }
    }

    /// <summary>
    /// What the ship's console shows about the hypotheses. Null until the register is full.
    /// </summary>
    public string? GetStatus(EntityUid? ship)
    {
        if (!TryComp<AbductorResearchProgramComponent>(ship, out var program) || !program.Started)
            return null;

        return program.Current is { } current && _prototype.TryIndex(current, out var proto)
            ? Loc.GetString("abductor-console-hypothesis", ("hypothesis", proto.Name), ("confirmed", program.Confirmed))
            : Loc.GetString("abductor-console-hypothesis-pending", ("confirmed", program.Confirmed));
    }

    /// <summary>
    /// Whether the current hypothesis lets the chamber swap the minds of these two specimens.
    /// </summary>
    public bool IsSwapAuthorised(EntityUid ship, EntityUid first, EntityUid second, [NotNullWhen(false)] out string? reason)
    {
        reason = null;
        if (!TryComp<AbductorResearchProgramComponent>(ship, out var program)
            || !TryGetCondition<AbductorMindSwapConditionComponent>(program, out var condition))
        {
            reason = Loc.GetString("abductor-swap-not-authorised");
            return false;
        }

        if (condition.DifferentDepartments
            && GetDepartment(first) is { } department
            && department == GetDepartment(second))
        {
            reason = Loc.GetString("abductor-swap-same-department");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Whether the Curator has asked this ship for the resonance and has not got it yet.
    /// </summary>
    public bool IsResonanceOpen(EntityUid? ship)
    {
        return TryComp<AbductorResearchProgramComponent>(ship, out var program) && program.FinalIssued && !program.FinalDone;
    }

    private void OnGetProgress(Entity<AbductorHypothesisComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = ent.Comp.Progress;
    }

    private void OnGetResonanceProgress(Entity<AbductorResonanceConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = ent.Comp.Done ? 1f : 0f;
    }

    private void OnResonanceCompleted(Entity<AbductorShipComponent> ent, ref AbductorResonanceCompletedEvent args)
    {
        if (!TryComp<AbductorResearchProgramComponent>(ent, out var program) || !program.FinalIssued || program.FinalDone)
            return;

        program.FinalDone = true;
        foreach (var objective in program.FinalObjectives)
        {
            if (TryComp<AbductorResonanceConditionComponent>(objective, out var condition))
                condition.Done = true;
        }

        _ship.Say(ent, program.FinalDoneLine);
    }

    private void OnExperiment(Entity<AbductorShipComponent> ent, ref AbductorExperimentRecordedEvent args)
    {
        var program = EnsureComp<AbductorResearchProgramComponent>(ent);
        if (!program.Started)
        {
            if (ent.Comp.Experiments < GetQuota(ent, program))
                return;

            program.Started = true;
            program.NextAt = _timing.CurTime + program.FirstDelay;
            _ship.Say(ent, OpenedLine);
            return;
        }

        if (!TryGetCondition<AbductorCatalogueConditionComponent>(program, out var condition))
            return;

        program.Catalogued++;
        Advance(ent, program, program.Catalogued, condition.Specimens);
    }

    private void OnPulsed(Entity<AbductorShipComponent> ent, ref AbductorGlandPulsedEvent args)
    {
        if (!TryComp<AbductorResearchProgramComponent>(ent, out var program)
            || !TryGetCondition<AbductorPulseConditionComponent>(program, out var condition))
        {
            return;
        }

        var witnesses = CountWitnesses(args.Where, args.Specimen, condition);
        if (witnesses < condition.MinWitnesses || witnesses > condition.MaxWitnesses)
        {
            _ship.Notify(args.User, Loc.GetString("abductor-hypothesis-unmet"));
            return;
        }

        var now = _timing.CurTime;
        ForgetExpiredPulses(program, condition, now);
        program.Pulsed[args.Specimen] = now;
        Advance(ent, program, program.Pulsed.Count, condition.Specimens);
    }

    private bool ForgetExpiredPulses(AbductorResearchProgramComponent program, AbductorPulseConditionComponent condition, TimeSpan now)
    {
        if (condition.Window is not { } window)
            return false;

        _expired.Clear();
        foreach (var (specimen, at) in program.Pulsed)
        {
            if (now - at > window)
                _expired.Add(specimen);
        }

        foreach (var specimen in _expired)
        {
            program.Pulsed.Remove(specimen);
        }

        return _expired.Count > 0;
    }

    private void OnSwapped(Entity<AbductorShipComponent> ent, ref AbductorMindsSwappedEvent args)
    {
        if (TryComp<AbductorResearchProgramComponent>(ent, out var program)
            && TryGetCondition<AbductorMindSwapConditionComponent>(program, out _))
        {
            Advance(ent, program, 1, 1);
        }
    }

    private void OnConsoleVerbs(Entity<AbductorStatusConsoleComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess
            || !args.CanInteract
            || !HasComp<AbductorComponent>(args.User)
            || Transform(ent).GridUid is not { } grid
            || !TryComp<AbductorShipComponent>(grid, out var ship)
            || !TryComp<AbductorResearchProgramComponent>(grid, out var program)
            || program.Current == null)
        {
            return;
        }

        var tooSoon = _timing.CurTime < program.IssuedAt + program.DropCooldown;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("abductor-hypothesis-drop-verb"),
            Disabled = tooSoon,
            Message = tooSoon ? Loc.GetString("abductor-hypothesis-drop-too-soon") : null,
            Act = () => Drop((grid, ship), program),
        });
    }

    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.PostRound)
            return;

        var query = EntityQueryEnumerator<AbductorResearchProgramComponent, AbductorShipComponent>();
        while (query.MoveNext(out var uid, out var program, out var ship))
        {
            Withdraw((uid, ship), program);
            Close(program);
            program.NextAt = null;
        }
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<EntityPrototype>())
            BuildPool();
    }

    private void BuildPool()
    {
        _pool.Clear();
        foreach (var proto in _prototype.EnumeratePrototypes<EntityPrototype>())
        {
            if (!proto.Abstract && proto.TryComp<AbductorHypothesisComponent>(out var hypothesis, Factory))
                _pool[proto.ID] = hypothesis.Weight;
        }
    }

    private void Issue(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program)
    {
        if (Pick(ship, program) is not { } id)
        {
            program.NextAt = _timing.CurTime + program.NextDelay;
            return;
        }

        program.NextAt = null;

        program.Current = id;
        program.IssuedAt = _timing.CurTime;
        program.Catalogued = 0;
        program.Pulsed.Clear();
        program.Objectives.Clear();
        AddObjectives(ship, id, program.Objectives);

        if (TryGetCondition<AbductorHypothesisComponent>(program, out var hypothesis))
            _ship.Say(ship, hypothesis.Line);

        _adminLog.Add(LogType.Action, LogImpact.Low, $"Abductor ship {ToPrettyString(ship):ship} received the hypothesis {id}");
    }

    private void IssueFinal(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program)
    {
        program.FinalIssued = true;
        AddObjectives(ship, program.FinalObjective, program.FinalObjectives);
        _ship.Say(ship, program.FinalLine);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"Abductor ship {ToPrettyString(ship):ship} was asked for the gland resonance");
    }

    private void AddObjectives(Entity<AbductorShipComponent> ship, EntProtoId id, List<EntityUid> added)
    {
        foreach (var mindId in ship.Comp.CrewMinds)
        {
            if (!TryComp<MindComponent>(mindId, out var mind)
                || !_objectives.TryCreateObjective((mindId, mind), id, out var objective))
            {
                continue;
            }

            _mind.AddObjective(mindId, mind, objective.Value);
            added.Add(objective.Value);
        }
    }

    private EntProtoId? Pick(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program)
    {
        Survey();
        CollectFeasible(ship, program.Remaining, null);
        if (_candidates.Count == 0)
        {
            program.Remaining.Clear();
            program.Remaining.AddRange(_pool.Keys);
            CollectFeasible(ship, program.Remaining, program.Last);
            if (_candidates.Count == 0 && program.Last is { } last && IsFeasible(ship, last))
                _candidates.Add(last);
        }

        if (_candidates.Count == 0)
            return null;

        var total = 0f;
        foreach (var id in _candidates)
        {
            total += _pool.GetValueOrDefault(id);
        }

        var roll = _random.NextFloat(total);
        var picked = _candidates[^1];
        foreach (var id in _candidates)
        {
            roll -= _pool.GetValueOrDefault(id);
            if (roll > 0f)
                continue;

            picked = id;
            break;
        }

        program.Remaining.Remove(picked);
        return picked;
    }

    private void CollectFeasible(Entity<AbductorShipComponent> ship, List<EntProtoId> from, EntProtoId? except)
    {
        _candidates.Clear();
        foreach (var id in from)
        {
            if (id != except && IsFeasible(ship, id))
                _candidates.Add(id);
        }
    }

    private void Survey()
    {
        _carriers.Clear();
        _glands.GetCarriers(_carriers);

        _crew.Clear();
        var query = EntityQueryEnumerator<MobStateComponent, MindContainerComponent>();
        while (query.MoveNext(out var uid, out var mobState, out _))
        {
            if (IsWitness((uid, mobState), null))
                _crew.Add((uid, mobState));
        }
    }

    private bool IsFeasible(Entity<AbductorShipComponent> ship, EntProtoId id)
    {
        if (!_prototype.TryIndex(id, out var proto))
            return false;

        if (proto.TryComp<AbductorPulseConditionComponent>(out var pulse, Factory))
            return CanPulse(pulse);

        if (proto.TryComp<AbductorMindSwapConditionComponent>(out var swap, Factory))
            return CanSwap(swap);

        return !proto.TryComp<AbductorCatalogueConditionComponent>(out var catalogue, Factory)
            || CountUnexamined(ship) >= catalogue.Specimens;
    }

    private bool CanPulse(AbductorPulseConditionComponent condition)
    {
        if (_carriers.Count < Math.Max(1, condition.Specimens))
            return false;

        if (condition.MinWitnesses <= 0)
            return true;

        var witnesses = 0;
        var witnessingCarriers = 0;
        foreach (var mob in _crew)
        {
            if (!IsWitness(mob, condition.WitnessDepartment))
                continue;

            witnesses++;
            if (_carriers.Contains(mob))
                witnessingCarriers++;
        }

        // A carrier does not count as a witness of its own pulse.
        return witnesses > condition.MinWitnesses
            || witnesses == condition.MinWitnesses && witnessingCarriers < _carriers.Count;
    }

    private bool CanSwap(AbductorMindSwapConditionComponent condition)
    {
        var count = 0;
        var mixed = false;
        ProtoId<DepartmentPrototype>? shared = null;
        foreach (var carrier in _carriers)
        {
            if (!_mindSwap.CanSwap(carrier))
                continue;

            var department = GetDepartment(carrier);
            if (count == 0)
                shared = department;
            else if (department == null || department != shared)
                mixed = true;

            count++;
        }

        return count >= 2 && (mixed || !condition.DifferentDepartments);
    }

    private int CountUnexamined(Entity<AbductorShipComponent> ship)
    {
        var count = 0;
        foreach (var mob in _crew)
        {
            if (HasComp<ActorComponent>(mob) && HasComp<BodyComponent>(mob) && !_ship.IsCatalogued(ship, mob))
                count++;
        }

        return count;
    }

    private void Advance(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program, int done, int needed)
    {
        var progress = needed > 0 ? MathF.Min(1f, done / (float) needed) : 1f;
        foreach (var objective in program.Objectives)
        {
            if (TryComp<AbductorHypothesisComponent>(objective, out var comp))
                comp.Progress = progress;
        }

        if (progress < 1f || !TryGetCondition<AbductorHypothesisComponent>(program, out var hypothesis))
            return;

        _adminLog.Add(LogType.Action, LogImpact.Low, $"Abductor ship {ToPrettyString(ship):ship} confirmed the hypothesis {program.Current}");
        program.Confirmed++;
        Close(program);
        _ship.Pay(ship, hypothesis.Credits);
        _ship.Say(ship, hypothesis.ConfirmedLine);

        var ev = new AbductorHypothesisConfirmedEvent(ship);
        RaiseLocalEvent(ship, ref ev, true);

        if (program.Confirmed >= program.FinalAfter && !program.FinalIssued)
            IssueFinal(ship, program);
    }

    private void Drop(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program)
    {
        if (program.Current == null || _timing.CurTime < program.IssuedAt + program.DropCooldown)
            return;

        Withdraw(ship, program);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"Abductor ship {ToPrettyString(ship):ship} dropped the hypothesis {program.Current}");
        Close(program);
        _ship.Say(ship, DroppedLine);
    }

    private void Withdraw(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program)
    {
        foreach (var mindId in ship.Comp.CrewMinds)
        {
            if (!TryComp<MindComponent>(mindId, out var mind))
                continue;

            var index = mind.Objectives.FindIndex(program.Objectives.Contains);
            if (index >= 0)
                _mind.TryRemoveObjective(mindId, mind, index);
        }
    }

    private void Close(AbductorResearchProgramComponent program)
    {
        program.Last = program.Current;
        program.Current = null;
        program.Objectives.Clear();
        program.Pulsed.Clear();
        program.NextAt = _timing.CurTime + program.NextDelay;
    }

    private bool TryGetCondition<T>(AbductorResearchProgramComponent program, [NotNullWhen(true)] out T? condition)
        where T : IComponent, new()
    {
        condition = default;
        return program.Current is { } current
            && _prototype.TryIndex(current, out var proto)
            && proto.TryComp(out condition, Factory);
    }

    private int GetQuota(Entity<AbductorShipComponent> ship, AbductorResearchProgramComponent program)
    {
        var quota = 0;
        foreach (var mindId in ship.Comp.CrewMinds)
        {
            if (!TryComp<MindComponent>(mindId, out var mind))
                continue;

            foreach (var objective in mind.Objectives)
            {
                if (HasComp<AbductorExperimentsConditionComponent>(objective))
                    quota = Math.Max(quota, _number.GetTarget(objective));
            }
        }

        return quota > 0 ? quota : program.FallbackQuota;
    }

    private int CountWitnesses(EntityCoordinates where, EntityUid specimen, AbductorPulseConditionComponent condition)
    {
        _nearby.Clear();
        _lookup.GetEntitiesInRange(where, condition.Range, _nearby, LookupFlags.Uncontained);

        var count = 0;
        foreach (var mob in _nearby)
        {
            if (mob.Owner != specimen && IsWitness(mob, condition.WitnessDepartment))
                count++;
        }

        return count;
    }

    private bool IsWitness(Entity<MobStateComponent> mob, ProtoId<DepartmentPrototype>? department)
    {
        if (HasComp<AbductorComponent>(mob)
            || !_mobState.IsAlive(mob, mob.Comp)
            || !_mind.TryGetMind(mob, out var mindId, out _))
        {
            return false;
        }

        return department is not { } wanted
            || _jobs.MindTryGetJobId(mindId, out var job)
            && job is { } jobId
            && _prototype.Index(wanted).Roles.Contains(jobId);
    }

    private ProtoId<DepartmentPrototype>? GetDepartment(EntityUid mob)
    {
        return _mind.TryGetMind(mob, out var mindId, out _)
            && _jobs.MindTryGetJobId(mindId, out var job)
            && job is { } jobId
            && _jobs.TryGetPrimaryDepartment(jobId, out var department)
            ? department.ID
            : null;
    }
}
