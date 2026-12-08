using System.Linq;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Random.Helpers;
using Content.Shared.Storage.Components;

namespace Content.Server._Polonium.Medical.PatientIntake;

/// <summary>
/// The machine's console: medics pick a case from the offers, and the tray opens for its patients
/// and closes only when they hand a patient back.
/// </summary>
public sealed partial class PatientIntakeSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    private static readonly TimeSpan UiUpdateDelay = TimeSpan.FromSeconds(1);

    private void InitializeConsole()
    {
        Subs.BuiEvents<PatientIntakeMachineComponent>(PatientIntakeUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<PatientIntakeAcceptMessage>(OnAccept);
            subs.Event<PatientIntakeRejectMessage>(OnReject);
            subs.Event<PatientIntakeReturnMessage>(OnReturn);
            subs.Event<PatientIntakeMarkMissingMessage>(OnMarkMissing);
        });
    }

    private void OnUiOpened(Entity<PatientIntakeMachineComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    /// <summary>
    /// Refreshes open consoles once a second; the clocks tick on the client in between.
    /// </summary>
    private void UpdateConsole(Entity<PatientIntakeMachineComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextUiUpdate || !_ui.IsUiOpen(ent.Owner, PatientIntakeUiKey.Key))
            return;

        UpdateUi(ent);
    }

    private PatientIntakeOffer RollOffer(Entity<PatientIntakeMachineComponent> ent, PatientIntakeCasePrototype caseProto)
    {
        return new PatientIntakeOffer
        {
            Id = ent.Comp.NextOfferId++,
            Proto = caseProto.ID,
            Payout = _random.Next(caseProto.PayMin, caseProto.PayMax + 1),
            Window = caseProto.WindowMin + (caseProto.WindowMax - caseProto.WindowMin) * _random.NextDouble(),
            Patients = _random.Next(caseProto.PatientsMin, caseProto.PatientsMax + 1),
        };
    }

    /// <summary>
    /// Starts a case of any kind, regardless of staff.
    /// </summary>
    public void StartRandomCase(Entity<PatientIntakeMachineComponent> ent, EntityStorageComponent storage)
    {
        var weights = _proto.EnumeratePrototypes<PatientIntakeCasePrototype>()
            .Where(c => c.Weight > 0)
            .ToDictionary(c => c, c => c.Weight);
        StartCase(ent, storage, _random.Pick(weights));
    }

    /// <summary>
    /// Replaces the offers with different case kinds. Kinds the staff can't take are offered too,
    /// locked, so the medics see what more hands would bring.
    /// </summary>
    private void RollOffers(Entity<PatientIntakeMachineComponent> ent)
    {
        ent.Comp.Offers.Clear();
        var weights = _proto.EnumeratePrototypes<PatientIntakeCasePrototype>()
            .Where(c => c.Weight > 0)
            .ToDictionary(c => c, c => c.Weight);

        while (ent.Comp.Offers.Count < ent.Comp.OfferCount && weights.Count > 0)
        {
            var pick = _random.Pick(weights);
            weights.Remove(pick);
            ent.Comp.Offers.Add(RollOffer(ent, pick));
        }

        ent.Comp.NextOffers = _timing.CurTime + ent.Comp.OfferRefresh;
        UpdateUi(ent);
    }

    private bool CanOperate(Entity<PatientIntakeMachineComponent> ent, EntityUid user)
    {
        if (!_access.FindAccessTags(user).Contains(ent.Comp.EnableAccess))
        {
            _popup.PopupEntity(Loc.GetString("patient-intake-popup-console-access"), ent, user);
            return false;
        }

        return true;
    }

    private void OnAccept(Entity<PatientIntakeMachineComponent> ent, ref PatientIntakeAcceptMessage args)
    {
        var user = args.Actor;
        var id = args.Offer;
        if (ent.Comp.Case != null
            || !_cfg.GetCVar(CCVars.PatientIntakeEnabled)
            || !IsRunning(ent)
            || ent.Comp.Offers.Find(o => o.Id == id) is not { } offer
            || !TryComp<EntityStorageComponent>(ent, out var storage)
            || !CanOperate(ent, user))
            return;

        var caseProto = _proto.Index(offer.Proto);
        if (CountMedics(ent) < caseProto.MinMedics)
        {
            _popup.PopupEntity(Loc.GetString("patient-intake-popup-staff", ("count", caseProto.MinMedics)), ent, user);
            return;
        }

        if (!IsTrayClear(ent, storage))
        {
            _popup.PopupEntity(Loc.GetString("patient-intake-popup-tray-busy"), ent, user);
            return;
        }

        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):user} accepted a {offer.Proto} case on {ToPrettyString(ent):machine}");
        StartCase(ent, storage, offer);
        UpdateUi(ent);
    }

    private void OnReject(Entity<PatientIntakeMachineComponent> ent, ref PatientIntakeRejectMessage args)
    {
        var id = args.Offer;
        if (!CanOperate(ent, args.Actor) || ent.Comp.Offers.RemoveAll(o => o.Id == id) == 0)
            return;

        UpdateUi(ent);
    }

    private void OnReturn(Entity<PatientIntakeMachineComponent> ent, ref PatientIntakeReturnMessage args)
    {
        var user = args.Actor;
        if (ent.Comp.Case == null
            || !TryComp<EntityStorageComponent>(ent, out var storage)
            || !storage.Open
            || !CanOperate(ent, user))
            return;

        // Exactly the patients the close would take in.
        var patients = GetEntitiesToInsert(ent, storage).Where(e => IsCasePatient(ent, e)).ToList();
        if (patients.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("patient-intake-popup-no-return"), ent, user);
            return;
        }

        if (!args.Confirmed)
        {
            var lines = new List<string>();
            foreach (var patient in patients)
            {
                var failures = GetFailures((patient, Comp<PatientIntakePatientComponent>(patient)));
                if (failures.Count == 0)
                    continue;

                lines.Add(Loc.GetString("patient-intake-return-unfit", ("name", Name(patient))));
                lines.AddRange(failures.Select(FailureText));
            }

            if (lines.Count > 0)
            {
                _ui.ServerSendUiMessage(ent.Owner, PatientIntakeUiKey.Key, new PatientIntakeReturnWarningMessage(lines), user);
                return;
            }
        }

        // Refused, with a popup, when a crew member or a foreign body is on the tray.
        ent.Comp.ConsoleClosing = true;
        try
        {
            _storage.TryCloseStorage(ent, user);
        }
        finally
        {
            ent.Comp.ConsoleClosing = false;
        }

        UpdateUi(ent);
    }

    private void OnMarkMissing(Entity<PatientIntakeMachineComponent> ent, ref PatientIntakeMarkMissingMessage args)
    {
        TryMarkMissing(ent, args.Actor);
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<PatientIntakeMachineComponent> ent)
    {
        ent.Comp.NextUiUpdate = _timing.CurTime + UiUpdateDelay;

        var offers = new List<PatientIntakeOfferData>();
        foreach (var offer in ent.Comp.Offers)
        {
            var caseProto = _proto.Index(offer.Proto);
            var share = offer.Payout / (float) offer.Patients;
            var symptoms = caseProto.Issues?
                .Select(i => Loc.GetString(_proto.Index(i).Symptom, ("part", string.Empty)))
                .ToList() ?? [];
            offers.Add(new PatientIntakeOfferData(offer.Id, offer.Proto, offer.Payout, offer.Window, offer.Patients,
                caseProto.MinMedics, caseProto.DebitOnTimeout ? (int) (share * caseProto.DebitFraction) : 0, symptoms));
        }

        PatientIntakeActiveData? active = null;
        if (ent.Comp.Case is { } activeCase)
        {
            var caseProto = _proto.Index(activeCase.Proto);
            var patients = new List<PatientIntakePatientData>();
            foreach (var patient in activeCase.Patients)
            {
                if (!TryComp<PatientIntakePatientComponent>(patient, out var comp))
                    continue;

                patients.Add(new PatientIntakePatientData(Name(patient),
                    CompOrNull<HumanoidProfileComponent>(patient)?.Species,
                    comp.ClockStart,
                    IssueLines(comp, caseProto)));
            }

            active = new PatientIntakeActiveData(ent.Comp.CaseCount, activeCase.Proto, activeCase.Payout, activeCase.Window,
                Debit(activeCase) * (activeCase.Patients.Count + activeCase.ToSpawn), activeCase.ToSpawn, patients);
        }

        TimeSpan? nextOffers = null;
        if (ent.Comp.Case == null && IsRunning(ent))
            nextOffers = ent.Comp.Offers.Count > 0 ? ent.Comp.NextOffers : _timing.CurTime + ent.Comp.UntilNextCase;

        _ui.SetUiState(ent.Owner, PatientIntakeUiKey.Key,
            new PatientIntakeBuiState(CountMedics(ent), nextOffers, ent.Comp.OfferRefresh, offers, active, ent.Comp.History));
    }
}
