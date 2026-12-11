// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Access;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.DeviceLinking;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Radio;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Medical.PatientIntake;

/// <summary>
/// Morgue-like machine that delivers NPC patients with generated injuries and pays the
/// department account when they come back healthy.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class PatientIntakeMachineComponent : Component
{
    /// <summary>
    /// The on/off toggle. Losing power also stops it, without flipping this.
    /// </summary>
    [DataField]
    public bool Enabled = true;

    /// <summary>
    /// Needed to switch the machine on. Anyone can switch it off.
    /// </summary>
    [DataField]
    public ProtoId<AccessLevelPrototype> EnableAccess = "Medical";

    /// <summary>
    /// Any of these lets someone mark the active case as missing.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> MarkMissingAccess = new() { "ChiefMedicalOfficer", "Captain" };

    [DataField]
    public ProtoId<CargoAccountPrototype> Account = "Medical";

    [DataField]
    public ProtoId<RadioChannelPrototype> Channel = "Medical";

    /// <summary>
    /// Jobs that can treat a patient. Only these count as staff when rolling a case, so a chemist
    /// or psychologist alone doesn't get one.
    /// </summary>
    [DataField]
    public List<ProtoId<JobPrototype>> ClinicalJobs = new(DefaultClinicalJobs);

    /// <summary>
    /// The clinical jobs everywhere a machine asks whether medbay is staffed, such as the autodoc.
    /// </summary>
    public static readonly ProtoId<JobPrototype>[] DefaultClinicalJobs = ["MedicalDoctor", "ChiefMedicalOfficer", "Paramedic", "MedicalIntern"];

    /// <summary>
    /// A case nobody finishes expires this many time limits after its patient was delivered (or the
    /// tray opened), with the same debit as marking it missing, so an unstaffed shift doesn't block the machine.
    /// </summary>
    [DataField]
    public float ExpireAfterWindows = 2f;

    [DataField]
    public ProtoId<SourcePortPrototype> FaxPort = "PatientIntakeFax";

    [DataField]
    public ProtoId<RandomHumanoidSettingsPrototype> Humanoid = "PatientIntakePatient";

    /// <summary>
    /// Clothing groups a patient can arrive in, picked by their weight.
    /// </summary>
    [DataField]
    public List<ProtoId<PatientIntakeOutfitPrototype>> Outfits = new();

    /// <summary>
    /// Extra gear per species, e.g. nitrogen internals for Vox.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<SpeciesPrototype>, ProtoId<StartingGearPrototype>> SpeciesGear = new();

    /// <summary>
    /// Delay between patients of a mass casualty case.
    /// </summary>
    [DataField]
    public TimeSpan PopDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Payout cut when any issued gear is missing from the tray. Fixed, so it never outweighs the treatment.
    /// </summary>
    [DataField]
    public float GearCut = 0.5f;

    /// <summary>
    /// Share of a passed patient's pay that goes to the personal account of whoever returned them.
    /// Taken out of the case's pay, so the department gets the rest.
    /// </summary>
    [DataField]
    public float BonusFraction = 0.1f;

    /// <summary>
    /// How many case offers the console shows at once.
    /// </summary>
    [DataField]
    public int OfferCount = 3;

    /// <summary>
    /// How often untaken offers are replaced with new ones.
    /// </summary>
    [DataField]
    public TimeSpan OfferRefresh = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Finished cases kept for the console's shift list.
    /// </summary>
    [DataField]
    public int HistoryLength = 5;

    /// <summary>
    /// How long a patient stays in stasis after the tray ejects them, so they can be moved to a bed.
    /// </summary>
    [DataField]
    public TimeSpan StasisTime = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Metabolism slowdown during that stasis, the same as a stasis bed.
    /// </summary>
    [DataField]
    public float StasisMultiplier = 10f;

    /// <summary>
    /// When the tray last opened or delivered a patient. Patients whose clock started then were just
    /// delivered, so returning an earlier patient leaves them on the tray.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan LastOpened;

    /// <summary>
    /// How long before a patient's time limit the machine warns on the radio.
    /// </summary>
    [DataField]
    public TimeSpan WarnBefore = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Time left until offers appear after a case. Only counts down while the machine is on and powered.
    /// </summary>
    [ViewVariables]
    public TimeSpan UntilNextCase;

    /// <summary>
    /// Full length of the current wait before offers, for the console's countdown bar.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextCaseWait;

    [ViewVariables]
    public PatientIntakeCase? Case;

    /// <summary>
    /// Cases the medics can take. Empty while a case runs or before the first offers.
    /// </summary>
    [ViewVariables]
    public List<PatientIntakeOffer> Offers = new();

    /// <summary>
    /// When untaken offers are replaced.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextOffers;

    [ViewVariables]
    public int NextOfferId;

    /// <summary>
    /// Recently finished cases, newest first.
    /// </summary>
    [ViewVariables]
    public List<PatientIntakeHistoryData> History = new();

    /// <summary>
    /// Set while the console closes the tray, the only way it closes. Hands never open or close it.
    /// </summary>
    [ViewVariables]
    public bool ConsoleClosing;

    /// <summary>
    /// When the console UI was last refreshed for open windows.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextUiUpdate;

    /// <summary>
    /// Running case number, printed on papers.
    /// </summary>
    [ViewVariables]
    public int CaseCount;

    /// <summary>
    /// Net spesos of the last finished case.
    /// </summary>
    [ViewVariables]
    public int LastNet;

    /// <summary>
    /// Cases closed this round, for the round-end summary.
    /// </summary>
    [ViewVariables]
    public int CasesClosed;

    /// <summary>
    /// Net spesos paid to (or charged from) the account this round.
    /// </summary>
    [ViewVariables]
    public int TotalNet;
}

/// <summary>
/// A case the console offers, rolled in advance so the card shows what accepting it gives.
/// </summary>
public sealed class PatientIntakeOffer
{
    public int Id;

    public ProtoId<PatientIntakeCasePrototype> Proto;

    public int Payout;

    public TimeSpan Window;

    public int Patients;
}

public sealed class PatientIntakeCase
{
    public ProtoId<PatientIntakeCasePrototype> Proto;

    public int Payout;

    public TimeSpan Window;

    /// <summary>
    /// When the case started; the clock for an expiry while the tray stays shut.
    /// </summary>
    public TimeSpan Started;

    public int PatientsTotal;

    /// <summary>
    /// Patients not spawned yet (mass casualty).
    /// </summary>
    public int ToSpawn;

    public TimeSpan NextPop;

    /// <summary>
    /// Spawned and not yet judged.
    /// </summary>
    public HashSet<EntityUid> Patients = new();

    /// <summary>
    /// Pay minus debits so far; settled when the case ends.
    /// </summary>
    public int Net;

    public List<string> Receipt = new();

    /// <summary>
    /// Who returned each passed patient and what that patient earned, paid out when the case ends.
    /// </summary>
    public List<PatientIntakeBonus> Bonuses = new();

    /// <summary>
    /// The station whose account the case settles with, fixed when the case starts so moving
    /// the machine off the station doesn't skip the charge.
    /// </summary>
    public EntityUid? Station;
}

[Serializable, NetSerializable]
public enum PatientIntakeVisuals : byte
{
    Status,
}

[Serializable, NetSerializable]
public enum PatientIntakeStatus : byte
{
    Off,
    Ready,
    PatientWaiting,
    Busy,
}

public enum PatientIntakeVisualLayers : byte
{
    Light,
}

/// <summary>
/// A returner's claim to a bonus for one passed patient.
/// </summary>
/// <param name="Account">Personal account of the returner's ID card, null when they had none.</param>
/// <param name="Name">Returner's name for the receipt.</param>
/// <param name="Earned">What the patient earned for the case.</param>
public readonly record struct PatientIntakeBonus(int? Account, string Name, int Earned);
