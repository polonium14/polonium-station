using System.Linq;
using Content.Server._Polonium.Body;
using Content.Server._Polonium.Economy;
using Content.Server._Polonium.Medical.PatientIntake;
using Content.Server.Cargo.Systems;
using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Shared.Station.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared._Polonium.Medical.Autodoc;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared._Polonium.Medical.Surgery;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared.Access.Systems;
using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Containers;
using Content.Shared.Administration.Logs;
using Content.Shared.Atmos.Rotting;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Bed.Components;
using Content.Shared.Buckle.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Traits.Assorted;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.FixedPoint;

namespace Content.Server._Polonium.Medical.Autodoc;

public sealed partial class AutodocSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private BodyDebugSystem _bodyDebug = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private CirculationSystem _circulation = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private OrganRepairSurgerySystem _organRepairCheck = default!;
    [Dependency] private OrganRepairSystem _organRepair = default!;
    [Dependency] private PatientIntakeCheckSystem _check = default!;
    [Dependency] private PatientIntakeSystem _intake = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedRottingSystem _rotting = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedSurgerySystem _surgery = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private SurgicalCavitySystem _cavity = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    /// <summary>
    /// The share of an organ's full integrity the autodoc repairs it to, the same as the repair surgery.
    /// </summary>
    private const float RepairTo = 0.6f;

    private static readonly TimeSpan UiUpdateInterval = TimeSpan.FromSeconds(1);


    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<AutodocComponent>(AutodocUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>((uid, comp, _) => UpdateUi((uid, comp)));
            subs.Event<AutodocStartMessage>(OnStart);
            subs.Event<AutodocStopMessage>(OnStop);
            subs.Event<AutodocUnlockMessage>(OnUnlock);
            subs.Event<AutodocEjectMessage>(OnEject);
            subs.Event<BoundUIClosedEvent>(OnUiClosed);
        });

        SubscribeLocalEvent<AutodocComponent, EntInsertedIntoContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AutodocComponent, EntRemovedFromContainerMessage>(OnCardChanged);
    }

    /// <summary>
    /// Whatever goes in or comes out of the card slot ends the PIN session; a card leaving stops a paid treatment.
    /// </summary>
    private void OnCardChanged<T>(Entity<AutodocComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (args.Container.ID != AutodocComponent.CardSlotId)
            return;

        ent.Comp.UnlockedCard = null;
        if (ent.Comp.Queue.Count > 0 && !ent.Comp.Free)
            Finish(ent, Loc.GetString("autodoc-status-card-removed"));
        else
            UpdateUi(ent);
    }

    /// <summary>
    /// The PIN session ends once nobody has the window open, unless a paid treatment still runs on it.
    /// </summary>
    private void OnUiClosed(Entity<AutodocComponent> ent, ref BoundUIClosedEvent args)
    {
        if (ent.Comp.Queue.Count == 0 && !_ui.GetActors(ent.Owner, AutodocUiKey.Key).Any())
            ent.Comp.UnlockedCard = null;
    }

    private void OnUnlock(Entity<AutodocComponent> ent, ref AutodocUnlockMessage args)
    {
        if (GetCard(ent) is not { } card || !_bank.TryGetCardAccount(card, out var station, out var account))
        {
            _popup.PopupEntity(Loc.GetString("autodoc-error-no-account"), ent, args.Actor);
            return;
        }

        // Strings from the network can be null.
        var result = _bank.TryUsePin(station.Value, account, args.Pin ?? string.Empty, args.Actor);
        if (result == PersonalBankResult.Success)
            ent.Comp.UnlockedCard = card;
        else
            _popup.PopupEntity(Loc.GetString(PersonalBankSystem.GetErrorLocId(result)), ent, args.Actor);

        UpdateUi(ent);
    }

    /// <summary>
    /// Gives the card back into the user's hands. A paid treatment keeps its card locked in until it ends.
    /// </summary>
    private void OnEject(Entity<AutodocComponent> ent, ref AutodocEjectMessage args)
    {
        if (!_itemSlots.TryGetSlot(ent.Owner, AutodocComponent.CardSlotId, out var slot) || slot.Item == null || slot.Locked)
            return;

        _itemSlots.TryEjectToHands(ent, slot, args.Actor);
    }

    private EntityUid? GetCard(Entity<AutodocComponent> ent)
    {
        return _itemSlots.TryGetSlot(ent.Owner, AutodocComponent.CardSlotId, out var slot) ? slot.Item : null;
    }

    private void LockCard(Entity<AutodocComponent> ent, bool locked)
    {
        if (_itemSlots.TryGetSlot(ent.Owner, AutodocComponent.CardSlotId, out var slot))
            _itemSlots.SetLock(ent.Owner, slot, locked);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<AutodocComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            var ent = (uid, comp);
            if (comp.Queue.Count > 0)
            {
                if (!_power.IsPowered(uid))
                    Finish(ent, Loc.GetString("autodoc-status-no-power"));
                else if (comp.Patient is not { } patient || !IsOnTable(ent, patient))
                    Finish(ent, Loc.GetString("autodoc-status-patient-left"));
                else if (now >= comp.StepEnd)
                {
                    var task = comp.Queue[0];
                    comp.Queue.RemoveAt(0);
                    comp.Done.Add(task);
                    if (Apply(ent, patient, task))
                        StartNext(ent);
                    else
                        Finish(ent, Loc.GetString("autodoc-status-revive-failed"));
                }
            }

            if (now < comp.NextUiUpdate)
                continue;

            comp.NextUiUpdate = now + UiUpdateInterval;
            UpdateUi(ent);
        }
    }

    private void OnStart(Entity<AutodocComponent> ent, ref AutodocStartMessage args)
    {
        var user = args.Actor;
        if (ent.Comp.Queue.Count > 0)
            return;

        if (!_power.IsPowered(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("autodoc-status-no-power"), ent, user);
            return;
        }

        if (FindPatient(ent) is not { } patient)
        {
            _popup.PopupEntity(Loc.GetString("autodoc-popup-no-patient"), ent, user);
            return;
        }

        // Bluespace NFZ pays for patients sent back healthy; a free machine would earn that money with nobody working.
        if (HasComp<PatientIntakePatientComponent>(patient))
        {
            _popup.PopupEntity(Loc.GetString("autodoc-popup-intake-patient"), ent, user);
            return;
        }

        var tasks = Plan(ent, patient, out _);
        if (tasks.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("autodoc-popup-nothing-to-do"), ent, user);
            return;
        }

        var revival = TrimForRevival(patient, tasks);
        ent.Comp.Free = revival || _access.FindAccessTags(user).Contains(ent.Comp.FreeAccess);
        ent.Comp.Payer = null;
        var paid = !ent.Comp.Free && tasks.Any(t => ent.Comp.Procedures[t.Procedure].Price > 0);
        if (paid)
        {
            // Paid only with the card in the slot, once its PIN was entered.
            if (ent.Comp.UnlockedCard is not { } card || GetCard(ent) != card)
            {
                _popup.PopupEntity(Loc.GetString("autodoc-popup-card"), ent, user);
                return;
            }

            if (!TryCharge(ent, card, ent.Comp.ScanPrice, Loc.GetString("autodoc-charge-scan"), out var error))
            {
                _popup.PopupEntity(error, ent, user);
                return;
            }

            ent.Comp.Payer = card;
            LockCard(ent, true);
        }

        ent.Comp.Patient = patient;
        ent.Comp.Queue = tasks;
        ent.Comp.Done.Clear();
        ent.Comp.Status = null;
        _adminLog.Add(LogType.Healed, LogImpact.Low,
            $"{ToPrettyString(user):user} started {ToPrettyString(ent):autodoc} on {ToPrettyString(patient):patient}, {(ent.Comp.Free ? "free" : "paid")}: {string.Join(", ", tasks.Select(t => t.Procedure))}");
        StartStep(ent);
    }

    private void OnStop(Entity<AutodocComponent> ent, ref AutodocStopMessage args)
    {
        if (ent.Comp.Queue.Count > 0)
            Finish(ent, Loc.GetString("autodoc-status-stopped"));
    }

    /// <summary>
    /// The patient strapped to an operating table or a stasis bed in reach, if there is one.
    /// </summary>
    public EntityUid? FindPatient(Entity<AutodocComponent> ent)
    {
        foreach (var (table, strap) in _lookup.GetEntitiesInRange<StrapComponent>(Transform(ent).Coordinates, ent.Comp.TableRange))
        {
            if (!IsTreatmentBed(table))
                continue;

            foreach (var buckled in strap.BuckledEntities)
            {
                if (HasComp<BodyComponent>(buckled))
                    return buckled;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether the patient is still strapped to the table or bed in reach.
    /// </summary>
    private bool IsOnTable(Entity<AutodocComponent> ent, EntityUid patient)
    {
        return TryComp<BuckleComponent>(patient, out var buckle)
               && buckle.BuckledTo is { } table
               && IsTreatmentBed(table)
               && _transform.InRange(Transform(table).Coordinates, Transform(ent).Coordinates, ent.Comp.TableRange);
    }

    /// <summary>
    /// An operating table, or a stasis bed that keeps the patient from dying or rotting during a long treatment.
    /// </summary>
    private bool IsTreatmentBed(EntityUid uid)
    {
        return HasComp<OperatingTableComponent>(uid) || HasComp<StasisBedComponent>(uid);
    }

    /// <summary>
    /// What the autodoc would do for the patient, in order, and what only a surgeon can fix.
    /// </summary>
    public List<AutodocTask> Plan(Entity<AutodocComponent> ent, EntityUid patient, out List<string> forSurgeon)
    {
        var tasks = new List<AutodocTask>();
        forSurgeon = new List<string>();

        foreach (var failure in _check.Check(patient))
        {
            switch (failure.Kind)
            {
                case IntakeFailureKind.Dead:
                    if (CanRevive(ent, patient))
                        tasks.Add(new(AutodocProcedure.Revive, null, null));
                    else
                        forSurgeon.Add(Loc.GetString("autodoc-surgeon-revive"));
                    break;
                // Damage only the whole body shows, like poison, is no wound to dress.
                case IntakeFailureKind.LimbDamage:
                    tasks.Add(new(AutodocProcedure.TreatWounds, failure.Target, failure.Subject));
                    break;
                case IntakeFailureKind.Bleeding:
                    tasks.Add(new(AutodocProcedure.StopBleeding, null, null));
                    break;
                case IntakeFailureKind.LowBlood:
                    tasks.Add(new(AutodocProcedure.Blood, null, null));
                    break;
                case IntakeFailureKind.HarmfulReagent:
                    tasks.Add(new(AutodocProcedure.Dialysis, null, null));
                    break;
                case IntakeFailureKind.Trauma:
                    tasks.Add(new(AutodocProcedure.SetBone, failure.Target, failure.Subject));
                    break;
                case IntakeFailureKind.UnfinishedSurgery:
                    tasks.Add(new(AutodocProcedure.CloseIncision, failure.Target, failure.Subject));
                    break;
                case IntakeFailureKind.CavityItem:
                    tasks.Add(new(AutodocProcedure.RemoveForeignObject, failure.Target, failure.Subject));
                    break;
                case IntakeFailureKind.OrganDamage:
                    if (failure.Target is { } organ && _organRepairCheck.TryGetRepairTarget(organ, RepairTo, out _, out _))
                        tasks.Add(new(AutodocProcedure.RepairOrgan, organ, failure.Subject));
                    else
                        forSurgeon.Add(Loc.GetString("autodoc-surgeon-organ", ("subject", failure.Subject ?? string.Empty)));
                    break;
                case IntakeFailureKind.MissingPart:
                    forSurgeon.Add(Loc.GetString("autodoc-surgeon-missing", ("subject", failure.Subject is { } part ? _intake.PartName(part) : string.Empty)));
                    break;
                case IntakeFailureKind.Blind:
                    // Blindness from the trait is for life: nobody treats it, so it is not listed.
                    if (!HasComp<PermanentBlindnessComponent>(patient))
                        tasks.Add(new(AutodocProcedure.Eyes, null, null));
                    break;
            }
        }

        return tasks
            .Where(t => ent.Comp.Procedures.ContainsKey(t.Procedure))
            .Distinct()
            .OrderBy(t => t.Procedure)
            .ToList();
    }

    /// <summary>
    /// The free revival, all of it for free: the bleeding stops and the blood is back first, so the patient doesn't
    /// bleed out again, then the most damaged limbs are dressed one by one until the body is below the death
    /// threshold, then the revival. Whatever else the body needs, the woken patient pays for themselves.
    /// </summary>
    /// <returns>Whether the plan is a free revival.</returns>
    private bool TrimForRevival(EntityUid patient, List<AutodocTask> tasks)
    {
        if (!tasks.Any(t => t.Procedure == AutodocProcedure.Revive))
            return false;

        var wounds = tasks
            .Where(t => t.Procedure == AutodocProcedure.TreatWounds && t.Target != null)
            .OrderByDescending(t => _damageable.GetTotalDamage(t.Target!.Value))
            .ToList();
        tasks.RemoveAll(t => t.Procedure > AutodocProcedure.Blood);

        if (_mobThreshold.TryGetThresholdForState(patient, MobState.Dead, out var threshold))
        {
            var left = _damageable.GetTotalDamage(patient);
            foreach (var wound in wounds)
            {
                if (left < threshold)
                    break;

                tasks.Add(wound);
                left -= _damageable.GetTotalDamage(wound.Target!.Value);
            }
        }

        tasks.Add(new(AutodocProcedure.Revive, null, null));
        return true;
    }

    /// <summary>
    /// The free revival: only with no clinical staff around, and only a body a defibrillator could bring back
    /// whose heart still works.
    /// </summary>
    private bool CanRevive(Entity<AutodocComponent> ent, EntityUid patient)
    {
        return _mobState.IsDead(patient)
               && !_rotting.IsRotten(patient)
               && !HasComp<UnrevivableComponent>(patient)
               && !_circulation.IsStopped(patient)
               && _intake.CountMedics(_station.GetOwningStation(ent), PatientIntakeMachineComponent.DefaultClinicalJobs) == 0;
    }

    private void StartNext(Entity<AutodocComponent> ent)
    {
        if (ent.Comp.Queue.Count == 0)
        {
            Finish(ent, Loc.GetString("autodoc-status-done"), false);
            return;
        }

        StartStep(ent);
    }

    /// <summary>
    /// Starts the first queued procedure, skipping the ones no longer needed, and charges it.
    /// </summary>
    private void StartStep(Entity<AutodocComponent> ent)
    {
        if (ent.Comp.Patient is not { } patient)
            return;

        var plan = Plan(ent, patient, out _);
        while (ent.Comp.Queue.Count > 0 && !plan.Contains(ent.Comp.Queue[0]))
        {
            ent.Comp.Queue.RemoveAt(0);
        }

        if (ent.Comp.Queue.Count == 0)
        {
            Finish(ent, Loc.GetString("autodoc-status-done"), false);
            return;
        }

        var task = ent.Comp.Queue[0];
        var data = ent.Comp.Procedures[task.Procedure];
        if (!ent.Comp.Free && data.Price > 0)
        {
            string? error = null;
            if (ent.Comp.Payer is not { } payer || !TryCharge(ent, payer, data.Price, Describe(task), out error))
            {
                Finish(ent, Loc.GetString("autodoc-status-unpaid", ("error", error ?? string.Empty)));
                return;
            }
        }

        ent.Comp.StepEnd = _timing.CurTime + data.Duration;
        UpdateUi(ent);
    }

    /// <param name="error">The treatment ended early, shown in red.</param>
    private void Finish(Entity<AutodocComponent> ent, string status, bool error = true)
    {
        ent.Comp.StatusError = error;
        LockCard(ent, false);
        ent.Comp.Queue.Clear();
        ent.Comp.Patient = null;
        ent.Comp.Payer = null;
        ent.Comp.Status = status;
        UpdateUi(ent);
    }

    /// <summary>
    /// Takes <paramref name="price"/> from the account of the card and pays it to the department.
    /// </summary>
    private bool TryCharge(Entity<AutodocComponent> ent, EntityUid card, int price, string what, out string? error)
    {
        error = null;
        if (price <= 0)
            return true;

        if (!_bank.TryGetCardAccount(card, out var bank, out var account))
        {
            error = Loc.GetString("autodoc-error-no-account");
            return false;
        }

        if (account.Frozen)
        {
            error = Loc.GetString("autodoc-error-frozen");
            return false;
        }

        if (account.Balance < price)
        {
            error = Loc.GetString("autodoc-error-funds", ("price", price), ("balance", account.Balance));
            return false;
        }

        _bank.AdjustBalance(bank.Value, account, -price, PersonalBankTransactionKind.Purchase, what);
        _summary.Add(bank.Value, EconomyTotal.Vending, price);

        // An autodoc off any station keeps nothing: the money leaves the round.
        if (_station.GetOwningStation(ent) is { } station
            && TryComp<StationBankAccountComponent>(station, out var departments)
            && _cargo.TryGetAccount((station, departments), ent.Comp.Account, out _))
        {
            _cargo.UpdateBankAccount((station, departments), price, ent.Comp.Account);
        }

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(card):card} paid {price} spesos from account {account.Number} for {what} at {ToPrettyString(ent):autodoc}");
        return true;
    }

    /// <returns>False when a revival failed.</returns>
    private bool Apply(Entity<AutodocComponent> ent, EntityUid patient, AutodocTask task)
    {
        switch (task.Procedure)
        {
            case AutodocProcedure.Revive:
                if (!Revive(ent, patient))
                    return false;
                break;
            case AutodocProcedure.StopBleeding:
                foreach (var limb in GetLimbs(patient))
                {
                    _bodyDebug.TryStopBleeding(patient, limb);
                }

                if (TryComp<BloodstreamComponent>(patient, out var bloodstream) && bloodstream.BleedAmountNotFromWounds > 0)
                    _bloodstream.TryModifyBleedAmount((patient, bloodstream), -bloodstream.BleedAmountNotFromWounds);
                break;
            case AutodocProcedure.Blood:
                if (TryComp<BloodstreamComponent>(patient, out var blood))
                {
                    var missing = blood.BloodReferenceSolution.Volume * (1f - _bloodstream.GetBloodLevel((patient, blood)));
                    if (missing > FixedPoint2.Zero)
                        _bloodstream.TryModifyBloodLevel((patient, blood), missing);
                }
                break;
            case AutodocProcedure.RepairOrgan:
                if (task.Target is { } organ && _organRepairCheck.TryGetRepairTarget(organ, RepairTo, out var repairable, out var target))
                    _organRepair.Repair(repairable, target);
                break;
            case AutodocProcedure.SetBone:
                if (task.Target is { } bonePart && TryGetBoneCap(bonePart, out var cap))
                    _bodyDebug.TrySetBoneIntegrity(patient, bonePart, cap);
                break;
            case AutodocProcedure.CloseIncision:
                if (task.Target is { } opened)
                    _surgery.ClearUnfinishedSurgerySteps(opened);
                break;
            case AutodocProcedure.RemoveForeignObject:
                if (task.Target is { } cavity)
                    _cavity.DropContents(cavity);
                break;
            case AutodocProcedure.Dialysis:
                RemoveHarmfulReagents(patient);
                break;
            case AutodocProcedure.TreatWounds:
                if (task.Target is { } wounded)
                    _bodyDebug.TryHealLimb(patient, wounded);
                break;
            case AutodocProcedure.Eyes:
                if (TryComp<BlindableComponent>(patient, out var blindable) && blindable.EyeDamage > 0)
                    _blindable.AdjustEyeDamage((patient, blindable), -blindable.EyeDamage);
                break;
        }

        _adminLog.Add(LogType.Healed, LogImpact.Low,
            $"{ToPrettyString(ent):autodoc} did {task.Procedure} on {ToPrettyString(patient):patient}");
        return true;
    }

    /// <summary>
    /// Brings a body the earlier steps got below the death threshold back to critical, as a defibrillator would.
    /// </summary>
    private bool Revive(Entity<AutodocComponent> ent, EntityUid patient)
    {
        if (!CanRevive(ent, patient)
            || !TryComp<MobStateComponent>(patient, out var mobState)
            || !_mobThreshold.TryGetThresholdForState(patient, MobState.Dead, out var threshold)
            || _damageable.GetTotalDamage(patient) >= threshold)
            return false;

        _mobState.ChangeMobState(patient, MobState.Critical, mobState);
        _adminLog.Add(LogType.Healed, LogImpact.Medium,
            $"{ToPrettyString(ent):autodoc} revived {ToPrettyString(patient):patient} for free, no clinical staff on the station");

        if (_mind.TryGetMind(patient, out var mindId, out var mind)
            && mind.CurrentEntity != patient
            && _player.TryGetSessionById(mind.UserId, out var session))
            _eui.OpenEui(new ReturnToBodyEui(mind, _mind, _player), session);
        return true;
    }

    private void RemoveHarmfulReagents(EntityUid patient)
    {
        if (!TryComp<BloodstreamComponent>(patient, out var bloodstream)
            || !_solution.ResolveSolution(patient, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var solution))
            return;

        foreach (var (reagent, quantity) in solution.Contents.ToList())
        {
            if (_proto.TryIndex<ReagentPrototype>(reagent.Prototype, out var proto) && PatientIntakeCheckSystem.IsHarmful(proto))
                _solution.RemoveReagent(bloodstream.BloodSolution.Value, reagent, quantity);
        }
    }

    private bool TryGetBoneCap(EntityUid limb, out FixedPoint2 cap)
    {
        cap = FixedPoint2.Zero;
        if (!TryComp<WoundableComponent>(limb, out var woundable)
            || woundable.Bone?.ContainedEntities.FirstOrNull() is not { } bone
            || !TryComp<BoneComponent>(bone, out var boneComp))
            return false;

        cap = boneComp.IntegrityCap;
        return true;
    }

    private IEnumerable<EntityUid> GetLimbs(EntityUid patient)
    {
        if (!TryComp<BodyComponent>(patient, out var body))
            return [];

        return (body.Organs?.ContainedEntities ?? [])
            .Where(HasComp<WoundableComponent>)
            .ToList();
    }

    private string Describe(AutodocTask task)
    {
        var subject = task.Subject ?? string.Empty;
        return task.Procedure switch
        {
            AutodocProcedure.Revive => Loc.GetString("autodoc-procedure-revive"),
            AutodocProcedure.StopBleeding => Loc.GetString("autodoc-procedure-stop-bleeding"),
            AutodocProcedure.Blood => Loc.GetString("autodoc-procedure-blood"),
            AutodocProcedure.RepairOrgan => Loc.GetString("autodoc-procedure-repair-organ", ("subject", subject)),
            AutodocProcedure.SetBone => Loc.GetString("autodoc-procedure-set-bone", ("subject", subject)),
            AutodocProcedure.CloseIncision => Loc.GetString("autodoc-procedure-close-incision", ("subject", subject)),
            AutodocProcedure.RemoveForeignObject => Loc.GetString("autodoc-procedure-remove-object", ("subject", subject)),
            AutodocProcedure.Dialysis => Loc.GetString("autodoc-procedure-dialysis"),
            AutodocProcedure.TreatWounds => Loc.GetString("autodoc-procedure-treat-wounds", ("subject", subject)),
            AutodocProcedure.Eyes => Loc.GetString("autodoc-procedure-eyes"),
            _ => task.Procedure.ToString(),
        };
    }

    private void UpdateUi(Entity<AutodocComponent> ent)
    {
        if (!_ui.IsUiOpen(ent.Owner, AutodocUiKey.Key))
            return;

        var running = ent.Comp.Queue.Count > 0;
        var state = new AutodocBuiState
        {
            ScanPrice = ent.Comp.ScanPrice,
            Running = running,
            Free = ent.Comp.Free,
            Status = ent.Comp.Status,
            StatusError = ent.Comp.StatusError,
        };

        if (GetCard(ent) is { } card && _bank.TryGetCardAccount(card, out _, out var account))
        {
            state.CardOwner = account.OwnerName;
            state.CardUnlocked = ent.Comp.UnlockedCard == card;
            if (state.CardUnlocked)
                state.Balance = account.Balance;
        }

        if ((running ? ent.Comp.Patient : FindPatient(ent)) is { } patient)
        {
            state.Patient = Name(patient);
            state.PatientState = CompOrNull<MobStateComponent>(patient)?.CurrentState ?? MobState.Alive;
            state.Damage = _damageable.GetTotalDamage(patient).Float();

            if (running)
            {
                AddRows(ent, state, ent.Comp.Done, AutodocRowState.Done);
                AddRows(ent, state, ent.Comp.Queue.Take(1), AutodocRowState.Running);
                AddRows(ent, state, ent.Comp.Queue.Skip(1), AutodocRowState.Pending);

                var duration = ent.Comp.Procedures[ent.Comp.Queue[0].Procedure].Duration;
                var left = ent.Comp.StepEnd - _timing.CurTime;
                state.Progress = duration > TimeSpan.Zero ? Math.Clamp(1f - (float) (left / duration), 0f, 1f) : 1f;
                state.SecondsLeft = (float) Math.Max(0, left.TotalSeconds);
            }
            else
            {
                var tasks = Plan(ent, patient, out state.ForSurgeon);
                var full = tasks.ToList();
                state.Revival = TrimForRevival(patient, tasks);
                AddRows(ent, state, tasks, AutodocRowState.Pending);
                if (state.Revival)
                    AddRows(ent, state, full.Where(t => !tasks.Contains(t) && t.Procedure != AutodocProcedure.Revive), AutodocRowState.Later);
            }
        }

        _ui.SetUiState(ent.Owner, AutodocUiKey.Key, state);

        foreach (var actor in _ui.GetActors(ent.Owner, AutodocUiKey.Key))
        {
            var medic = _access.FindAccessTags(actor).Contains(ent.Comp.FreeAccess);
            _ui.ServerSendUiMessage(ent.Owner, AutodocUiKey.Key, new AutodocViewerMessage(medic), actor);
        }
    }

    private void AddRows(Entity<AutodocComponent> ent, AutodocBuiState state, IEnumerable<AutodocTask> tasks, AutodocRowState rowState)
    {
        foreach (var task in tasks)
        {
            var data = ent.Comp.Procedures[task.Procedure];
            // A free revival and its steps cost nothing; the paid treatment after it keeps its prices.
            var price = rowState != AutodocRowState.Later && (state.Revival || state.Running && state.Free) ? 0 : data.Price;
            state.Rows.Add(new AutodocRow(task.Procedure, Describe(task), (float) data.Duration.TotalSeconds, price, rowState));
        }
    }
}
