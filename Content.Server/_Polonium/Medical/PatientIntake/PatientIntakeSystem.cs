// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Body.Systems;
using Content.Server.Cargo.Systems;
using Content.Server.Fax;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Server.Radio.EntitySystems;
using Content.Server.Station.Systems;
using Content.Server.Storage.EntitySystems;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared._Polonium.Medical.Surgery;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.CCVar;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Systems;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Gibbing;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Random.Helpers;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Station.Systems;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Medical.PatientIntake;

public sealed partial class PatientIntakeSystem : SharedPatientIntakeSystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityStorageSystem _storage = default!;
    [Dependency] private FaxSystem _fax = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InternalsSystem _internals = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private PatientIntakeCheckSystem _check = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DeviceLinkSystem _deviceLink = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerReceiverSystem _power = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private StationSpawningSystem _spawning = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TraumaSystem _trauma = default!;
    [Dependency] private WoundSystem _wound = default!;
    [Dependency] private SurgicalCavitySystem _cavity = default!;
    [Dependency] private PatientIntakeStasisSystem _stasis = default!;

    private static readonly ProtoId<OrganCategoryPrototype> Torso = "Torso";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PatientIntakeMachineComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<PatientIntakeMachineComponent, EntityTerminatingEvent>(OnMachineTerminating);
        SubscribeLocalEvent<PatientIntakeMachineComponent, StorageAfterCloseEvent>(OnAfterClose);
        SubscribeLocalEvent<PatientIntakeMachineComponent, GetVerbsEvent<AlternativeVerb>>(OnGetToggleVerb);
        SubscribeLocalEvent<PatientIntakeMachineComponent, GetVerbsEvent<Verb>>(OnGetMarkMissingVerb);
        SubscribeLocalEvent<PatientIntakeMachineComponent, ExaminedEvent>(OnMachineExamined);

        SubscribeLocalEvent<PatientIntakePatientComponent, MindAddedMessage>(OnPatientMindAdded);
        SubscribeLocalEvent<PatientIntakePatientComponent, BeingGibbedEvent>(OnPatientGibbed);
        SubscribeLocalEvent<PatientIntakePatientComponent, EntityTerminatingEvent>(OnPatientTerminating);
        SubscribeLocalEvent<PatientIntakePatientComponent, ExaminedEvent>(OnPatientExamined);

        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEndText);

        InitializeGhostRole();
        InitializeConsole();
    }

    private void OnRoundEndText(ref RoundEndTextAppendEvent args)
    {
        var query = EntityQueryEnumerator<PatientIntakeMachineComponent>();
        var header = false;
        while (query.MoveNext(out var uid, out var machine))
        {
            if (machine.CasesClosed == 0)
                continue;

            if (!header)
            {
                args.AddLine(Loc.GetString("patient-intake-round-end-header"));
                header = true;
            }

            args.AddLine(Loc.GetString(machine.TotalNet < 0 ? "patient-intake-round-end-line-loss" : "patient-intake-round-end-line",
                ("cases", machine.CasesClosed), ("amount", Math.Abs(machine.TotalNet))));
        }
    }

    private void OnMapInit(Entity<PatientIntakeMachineComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.UntilNextCase = ent.Comp.NextCaseWait = TimeSpan.FromMinutes(_cfg.GetCVar(CCVars.PatientIntakeFirstDelay));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var enabled = _cfg.GetCVar(CCVars.PatientIntakeEnabled);
        var query = EntityQueryEnumerator<PatientIntakeMachineComponent, EntityStorageComponent>();
        while (query.MoveNext(out var uid, out var machine, out var storage))
        {
            var ent = (uid, machine);
            _appearance.SetData(uid, PatientIntakeVisuals.Status, GetStatus(ent, storage, enabled));
            if (!enabled)
                continue;

            UpdateConsole(ent);

            if (machine.Case is { } activeCase)
            {
                if (activeCase.ToSpawn > 0 && _timing.CurTime >= activeCase.NextPop && IsTrayClear(uid, storage))
                    PopPatient(ent, activeCase, storage);

                if (IsExpired(ent, activeCase))
                    MarkMissing(ent, activeCase, "patient-intake-receipt-expired");
                WarnNearLimit(ent, activeCase);
                continue;
            }

            if (!IsRunning(ent))
                continue;

            if (machine.Offers.Count > 0)
            {
                if (_timing.CurTime >= machine.NextOffers)
                    RollOffers(ent);
                continue;
            }

            machine.UntilNextCase -= TimeSpan.FromSeconds(frameTime);
            if (machine.UntilNextCase <= TimeSpan.Zero)
                RollOffers(ent);
        }
    }

    private bool IsExpired(Entity<PatientIntakeMachineComponent> ent, PatientIntakeCase activeCase)
    {
        var limit = activeCase.Window * ent.Comp.ExpireAfterWindows;
        foreach (var patient in activeCase.Patients)
        {
            var start = CompOrNull<PatientIntakePatientComponent>(patient)?.ClockStart ?? activeCase.Started;
            if (_timing.CurTime - start > limit)
                return true;
        }

        return false;
    }

    private PatientIntakeStatus GetStatus(Entity<PatientIntakeMachineComponent> ent, EntityStorageComponent storage, bool enabled)
    {
        if (!_power.IsPowered(ent.Owner))
            return PatientIntakeStatus.Off;

        if (ent.Comp.Case != null)
            return PatientIntakeStatus.Busy;

        return enabled && ent.Comp.Enabled ? PatientIntakeStatus.Ready : PatientIntakeStatus.Off;
    }

    private void WarnNearLimit(Entity<PatientIntakeMachineComponent> ent, PatientIntakeCase activeCase)
    {
        foreach (var patient in activeCase.Patients)
        {
            if (!TryComp<PatientIntakePatientComponent>(patient, out var comp)
                || comp.Warned
                || comp.ClockStart is not { } start
                || _timing.CurTime < start + activeCase.Window - ent.Comp.WarnBefore)
                continue;

            comp.Warned = true;
            var key = _proto.Index(activeCase.Proto).DebitOnTimeout ? "patient-intake-radio-warning-debit" : "patient-intake-radio-warning";
            _radio.SendRadioMessage(ent, Loc.GetString(key,
                ("name", Name(patient)), ("minutes", (int) Math.Ceiling(ent.Comp.WarnBefore.TotalMinutes))), ent.Comp.Channel, ent);
        }
    }

    public bool IsRunning(Entity<PatientIntakeMachineComponent> ent)
    {
        return ent.Comp.Enabled && _power.IsPowered(ent.Owner);
    }

    /// <summary>
    /// No body on the tray, or in it, that a delivered patient would land on.
    /// </summary>
    public bool IsTrayClear(EntityUid machine, EntityStorageComponent storage)
    {
        return !storage.Contents.ContainedEntities.Any(HasComp<BodyComponent>)
            && (!storage.Open || !GetTrayEntities(machine, storage).Any(HasComp<BodyComponent>));
    }

    /// <summary>
    /// Living, connected crew in a clinical job on the same station.
    /// </summary>
    private int CountMedics(Entity<PatientIntakeMachineComponent> ent)
    {
        return CountMedics(_station.GetOwningStation(ent), ent.Comp.ClinicalJobs.ToArray());
    }

    /// <summary>
    /// Living, connected crew in one of <paramref name="jobs"/> on <paramref name="station"/>.
    /// </summary>
    public int CountMedics(EntityUid? station, ProtoId<JobPrototype>[] jobs)
    {
        var count = 0;
        foreach (var mind in _mind.GetAliveHumans())
        {
            if (mind.Comp.UserId is not { } user
                || !_player.TryGetSessionById(user, out _)
                || !_jobs.MindHasJobWithId(mind, jobs)
                || mind.Comp.OwnedEntity is not { } body
                || _station.GetOwningStation(body) != station)
                continue;

            count++;
        }

        return count;
    }

    public void StartCase(Entity<PatientIntakeMachineComponent> ent, EntityStorageComponent storage, PatientIntakeCasePrototype caseProto)
    {
        StartCase(ent, storage, RollOffer(ent, caseProto));
    }

    private void StartCase(Entity<PatientIntakeMachineComponent> ent, EntityStorageComponent storage, PatientIntakeOffer offer)
    {
        var caseProto = _proto.Index(offer.Proto);
        var patients = offer.Patients;
        ent.Comp.Offers.Clear();
        ent.Comp.CaseCount++;
        ent.Comp.Case = new PatientIntakeCase
        {
            Proto = caseProto.ID,
            Payout = offer.Payout,
            Started = _timing.CurTime,
            Window = offer.Window,
            PatientsTotal = patients,
            ToSpawn = patients,
            Station = _station.GetOwningStation(ent),
        };

        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(ent):machine} started patient intake case #{ent.Comp.CaseCount} ({caseProto.ID}, {patients} patients, payout {ent.Comp.Case.Payout})");

        PopPatient(ent, ent.Comp.Case, storage);
    }

    /// <summary>
    /// Opens the tray if needed and delivers the next patient onto it, with its clock running.
    /// </summary>
    private void PopPatient(Entity<PatientIntakeMachineComponent> ent, PatientIntakeCase activeCase, EntityStorageComponent storage)
    {
        if (!storage.Open)
            _storage.OpenStorage((ent, storage));

        var caseProto = _proto.Index(activeCase.Proto);
        var tray = TrayCoordinates(ent, storage);
        var patient = SpawnPatient(ent, caseProto, tray);

        activeCase.Patients.Add(patient);
        activeCase.ToSpawn--;
        activeCase.NextPop = _timing.CurTime + ent.Comp.PopDelay;
        StartPatient(ent, patient);

        var caseFile = BuildCaseFile(ent, activeCase, caseProto, patient);
        if (!TrySendToFax(ent, caseFile.Name, caseFile.Content))
        {
            // No fax: the file lands on the tray with the patient.
            var paper = SpawnPaper(ent, caseFile.Name, caseFile.Content);
            _transform.SetCoordinates(paper, tray);
        }

        _radio.SendRadioMessage(ent, Loc.GetString("patient-intake-radio-arrived",
            ("case", Loc.GetString(caseProto.Name)),
            ("name", Name(patient)),
            ("patient", activeCase.PatientsTotal - activeCase.ToSpawn),
            ("total", activeCase.PatientsTotal)), ent.Comp.Channel, ent);
    }

    #region Storage

    /// <summary>
    /// The tray tile, where an opening ejects its contents.
    /// </summary>
    private EntityCoordinates TrayCoordinates(EntityUid machine, EntityStorageComponent storage)
    {
        var (pos, rot) = _transform.GetWorldPositionRotation(machine);
        return _transform.ToCoordinates(new MapCoordinates(pos + rot.RotateVec(storage.EnteringOffset), Transform(machine).MapID));
    }

    /// <summary>
    /// Starts a delivered patient's clock, its short stasis and the ghost role offer.
    /// </summary>
    private void StartPatient(Entity<PatientIntakeMachineComponent> ent, EntityUid patient)
    {
        var comp = Comp<PatientIntakePatientComponent>(patient);
        comp.ClockStart = _timing.CurTime;
        Dirty(patient, comp);
        // Marks the patient as just delivered, so returning an earlier one leaves it on the tray.
        ent.Comp.LastOpened = _timing.CurTime;
        Dirty(ent);
        _stasis.Start(patient, ent.Comp.StasisTime, ent.Comp.StasisMultiplier);
        OfferGhostRole((patient, comp));
    }

    private void OnAfterClose(Entity<PatientIntakeMachineComponent> ent, ref StorageAfterCloseEvent args)
    {
        if (ent.Comp.Case is not { } activeCase || !TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        var contents = storage.Contents.ContainedEntities.ToList();
        var returned = contents.Where(e => IsCasePatient(ent, e)).ToList();
        if (returned.Count == 0)
            return;

        foreach (var patient in returned)
        {
            JudgePatient(ent, activeCase, patient, args.User);
        }

        _adminLogger.Add(LogType.EntityDelete, LogImpact.Medium,
            $"{ToPrettyString(args.User):user} closed {ToPrettyString(ent):machine}, which took back case #{ent.Comp.CaseCount} and deleted {string.Join(", ", contents.Select(e => ToPrettyString(e)))}");

        foreach (var entity in contents)
        {
            // A ghost playing the patient goes back to the ghosts; only a played patient can get here with a mind.
            if (_mind.TryGetMind(entity, out var mindId, out var mind))
                _ghost.SpawnGhost((mindId, mind), entity);

            RemComp<PatientIntakePatientComponent>(entity);
            QueueDel(entity);
        }

        TryFinishCase(ent);

        // The tray stays open while the case has patients out or still to come.
        if (ent.Comp.Case != null)
            _storage.OpenStorage((ent, storage));
    }

    #endregion

    #region Patient events

    private void OnPatientMindAdded(Entity<PatientIntakePatientComponent> ent, ref MindAddedMessage args)
    {
        // A ghost who took the offered role plays the patient; any other mind voids it.
        if (ent.Comp.GhostRoleOffered)
            return;

        FailPatient(ent, "patient-intake-receipt-mind");
    }

    private void OnPatientGibbed(Entity<PatientIntakePatientComponent> ent, ref BeingGibbedEvent args)
    {
        FailPatient(ent, "patient-intake-receipt-gibbed");
    }

    private void OnPatientTerminating(Entity<PatientIntakePatientComponent> ent, ref EntityTerminatingEvent args)
    {
        FailPatient(ent, "patient-intake-receipt-destroyed");
    }

    /// <summary>
    /// Ends a patient's part of the case with a debit and turns them into an ordinary body.
    /// </summary>
    private void FailPatient(Entity<PatientIntakePatientComponent> ent, LocId reason)
    {
        var machine = ent.Comp.Machine;
        RemCompDeferred<PatientIntakePatientComponent>(ent);

        // Map teardown at round end deletes everything: the case is void, not failed.
        if (TerminatingOrDeleted(machine) || TerminatingOrDeleted(Transform(machine).MapUid))
            return;

        if (!TryComp<PatientIntakeMachineComponent>(machine, out var machineComp)
            || machineComp.Case is not { } activeCase
            || !activeCase.Patients.Remove(ent))
            return;

        var debit = Debit(activeCase);
        activeCase.Net -= debit;
        activeCase.Receipt.Add(Loc.GetString(reason, ("name", Name(ent)), ("amount", debit)));
        TryFinishCase((machine, machineComp));
    }

    private void OnPatientExamined(Entity<PatientIntakePatientComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange
            || _hands.GetActiveItem(args.Examiner) is not { } held
            || !HasComp<HealthAnalyzerComponent>(held))
            return;

        var failures = GetFailures(ent);
        using (args.PushGroup(nameof(PatientIntakeSystem)))
        {
            if (failures.Count == 0)
            {
                args.PushMarkup(Loc.GetString("patient-intake-examine-fit"));
                return;
            }

            args.PushMarkup(Loc.GetString("patient-intake-examine-unfit"));
            foreach (var failure in failures)
            {
                args.PushMarkup(Loc.GetString("patient-intake-examine-line", ("line", FailureText(failure))));
            }
        }
    }

    #endregion

    #region Machine interaction

    private void OnGetToggleVerb(Entity<PatientIntakeMachineComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;
        var enabling = !ent.Comp.Enabled;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(enabling ? "patient-intake-verb-on" : "patient-intake-verb-off"),
            Act = () => TryToggle(ent, user, enabling),
        });
    }

    public void TryToggle(Entity<PatientIntakeMachineComponent> ent, EntityUid user, bool enabling)
    {
        if (enabling && !_access.FindAccessTags(user).Contains(ent.Comp.EnableAccess))
        {
            _popup.PopupEntity(Loc.GetString("patient-intake-popup-access"), ent, user);
            return;
        }

        ent.Comp.Enabled = enabling;
        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):user} switched {ToPrettyString(ent):machine} {(enabling ? "on" : "off")}");
        _popup.PopupEntity(Loc.GetString(enabling ? "patient-intake-popup-on" : "patient-intake-popup-off"), ent, user);
    }

    private void OnGetMarkMissingVerb(Entity<PatientIntakeMachineComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Case is null)
            return;

        var user = args.User;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("patient-intake-verb-missing"),
            Act = () => TryMarkMissing(ent, user),
        });
    }

    public void TryMarkMissing(Entity<PatientIntakeMachineComponent> ent, EntityUid user)
    {
        if (ent.Comp.Case is not { } activeCase)
            return;

        var tags = _access.FindAccessTags(user);
        if (!ent.Comp.MarkMissingAccess.Any(tags.Contains))
        {
            _popup.PopupEntity(Loc.GetString("patient-intake-popup-missing-access"), ent, user);
            return;
        }

        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(user):user} marked patient intake case #{ent.Comp.CaseCount} on {ToPrettyString(ent):machine} as missing");
        MarkMissing(ent, activeCase);
    }

    /// <summary>
    /// Debits the case, leaves the patients as ordinary bodies and frees the machine.
    /// </summary>
    public void MarkMissing(Entity<PatientIntakeMachineComponent> ent, PatientIntakeCase activeCase, LocId? receipt = null)
    {
        // Patients already judged were paid or debited on return; only the outstanding ones count.
        var outstanding = activeCase.Patients.Count + activeCase.ToSpawn;

        foreach (var patient in activeCase.Patients)
        {
            ReleasePatient(patient);
        }

        activeCase.Patients.Clear();
        activeCase.ToSpawn = 0;

        // A released body left in the closed tray would keep the machine from starting another case.
        // With the patients cleared, opening doesn't start any clock.
        if (TryComp<EntityStorageComponent>(ent, out var storage)
            && !storage.Open
            && storage.Contents.ContainedEntities.Any(HasComp<BodyComponent>))
            _storage.OpenStorage((ent, storage));

        var debit = Debit(activeCase) * outstanding;
        activeCase.Net -= debit;
        receipt ??= "patient-intake-receipt-missing";
        activeCase.Receipt.Add(Loc.GetString(receipt.Value, ("amount", debit)));
        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(ent):machine} closed case #{ent.Comp.CaseCount} with {outstanding} patients outstanding ({receipt}), debit {debit}");
        TryFinishCase(ent);
    }

    private void ReleasePatient(EntityUid patient)
    {
        RemComp<PatientIntakePatientComponent>(patient);
    }

    private void OnMachineTerminating(Entity<PatientIntakeMachineComponent> ent, ref EntityTerminatingEvent args)
    {
        // Case voided and the bodies stay, but what returned patients already earned or cost is
        // settled, plus a hard order already past its deadline: smashing the machine dodges neither.
        // Nothing is settled when the whole map goes away at round end.
        if (ent.Comp.Case is not { } activeCase)
            return;

        var mapEnding = TerminatingOrDeleted(Transform(ent).MapUid);
        var debit = 0;
        if (_proto.Index(activeCase.Proto).DebitOnTimeout && !mapEnding)
        {
            foreach (var patient in activeCase.Patients)
            {
                if (TryComp<PatientIntakePatientComponent>(patient, out var comp)
                    && comp.ClockStart is { } start
                    && _timing.CurTime - start > activeCase.Window)
                    debit += Debit(activeCase);
            }
        }

        foreach (var patient in activeCase.Patients)
        {
            ReleasePatient(patient);
        }

        ent.Comp.Case = null;
        var net = mapEnding ? 0 : activeCase.Net - debit;
        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(ent):machine} destroyed during patient intake case #{ent.Comp.CaseCount}, net {net}");

        ent.Comp.TotalNet += ChargeAccount(ent, activeCase, PayBonuses(ent, activeCase, net, null));
    }

    private void OnMachineExamined(Entity<PatientIntakeMachineComponent> ent, ref ExaminedEvent args)
    {
        using (args.PushGroup(nameof(PatientIntakeSystem)))
        {
            args.PushMarkup(Loc.GetString(IsRunning(ent) ? "patient-intake-examine-running" : "patient-intake-examine-stopped"));

            if (ent.Comp.Case is not { } activeCase)
                return;

            args.PushMarkup(Loc.GetString("patient-intake-examine-case",
                ("case", Loc.GetString(_proto.Index(activeCase.Proto).Name))));

            // Each patient has its own clock: show the patient out the longest.
            TimeSpan? earliest = null;
            foreach (var patient in activeCase.Patients)
            {
                if (TryComp<PatientIntakePatientComponent>(patient, out var comp)
                    && comp.ClockStart is { } clock
                    && (earliest == null || clock < earliest))
                    earliest = clock;
            }

            if (earliest is not { } start)
                return;

            var left = start + activeCase.Window - _timing.CurTime;
            args.PushMarkup(left > TimeSpan.Zero
                ? Loc.GetString("patient-intake-examine-time", ("minutes", (int) Math.Ceiling(left.TotalMinutes)))
                : Loc.GetString("patient-intake-examine-overdue"));
        }
    }

    #endregion
}
