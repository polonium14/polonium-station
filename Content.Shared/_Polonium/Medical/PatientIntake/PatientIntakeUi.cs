using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Medical.PatientIntake;

[Serializable, NetSerializable]
public enum PatientIntakeUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class PatientIntakeBuiState(
    int staff,
    TimeSpan? nextOffers,
    TimeSpan nextOffersWait,
    List<PatientIntakeOfferData> offers,
    PatientIntakeActiveData? active,
    List<PatientIntakeHistoryData> history) : BoundUserInterfaceState
{
    /// <summary>
    /// Clinical crew on the station, as the machine counts them for case requirements.
    /// </summary>
    public readonly int Staff = staff;

    /// <summary>
    /// When the offers change next, or null while the machine is off or busy.
    /// </summary>
    public readonly TimeSpan? NextOffers = nextOffers;

    /// <summary>
    /// Full length of the wait that ends at <see cref="NextOffers"/>, for the countdown bar.
    /// </summary>
    public readonly TimeSpan NextOffersWait = nextOffersWait;

    public readonly List<PatientIntakeOfferData> Offers = offers;
    public readonly PatientIntakeActiveData? Active = active;
    public readonly List<PatientIntakeHistoryData> History = history;
}

/// <param name="Symptoms">Known before accepting only for cases with fixed issues.</param>
[Serializable, NetSerializable]
public sealed record PatientIntakeOfferData(
    int Id,
    ProtoId<PatientIntakeCasePrototype> Case,
    int Payout,
    TimeSpan Window,
    int Patients,
    int MinStaff,
    int LateDebit,
    List<string> Symptoms);

[Serializable, NetSerializable]
public sealed record PatientIntakeActiveData(
    int Number,
    ProtoId<PatientIntakeCasePrototype> Case,
    int Payout,
    TimeSpan Window,
    int MissingDebit,
    int ToSpawn,
    List<PatientIntakePatientData> Patients);

[Serializable, NetSerializable]
public sealed record PatientIntakePatientData(
    string Name,
    ProtoId<SpeciesPrototype>? Species,
    TimeSpan? ClockStart,
    List<string> Symptoms);

[Serializable, NetSerializable]
public sealed record PatientIntakeHistoryData(int Number, ProtoId<PatientIntakeCasePrototype> Case, int Net);

[Serializable, NetSerializable]
public sealed class PatientIntakeAcceptMessage(int offer) : BoundUserInterfaceMessage
{
    public readonly int Offer = offer;
}

[Serializable, NetSerializable]
public sealed class PatientIntakeRejectMessage(int offer) : BoundUserInterfaceMessage
{
    public readonly int Offer = offer;
}

/// <param name="confirmed">The user saw the failure list and returns the patients anyway.</param>
[Serializable, NetSerializable]
public sealed class PatientIntakeReturnMessage(bool confirmed) : BoundUserInterfaceMessage
{
    public readonly bool Confirmed = confirmed;
}

[Serializable, NetSerializable]
public sealed class PatientIntakeMarkMissingMessage : BoundUserInterfaceMessage;

/// <summary>
/// Sent back to a user who asked to return patients that would fail, with what fails.
/// </summary>
[Serializable, NetSerializable]
public sealed class PatientIntakeReturnWarningMessage(List<string> lines) : BoundUserInterfaceMessage
{
    public readonly List<string> Lines = lines;
}
