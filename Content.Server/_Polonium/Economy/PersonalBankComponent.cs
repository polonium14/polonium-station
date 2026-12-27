using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Roles;
using Content.Shared.Stacks;
using Content.Shared.StationRecords;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Personal bank accounts of a station's crew and the station's pay cycle. Lives on the station entity.
/// Accounts exist only for the round and are never sent to clients, because they hold every PIN.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(PersonalBankSystem), typeof(PaydaySystem))]
public sealed partial class PersonalBankComponent : Component
{
    /// <summary>
    /// Accounts by account number.
    /// </summary>
    [ViewVariables]
    public Dictionary<int, PersonalBankAccount> Accounts = new();

    /// <summary>
    /// Whether the first pay cycle has started. It starts with the round, once roundstart crew has spawned.
    /// </summary>
    [ViewVariables]
    public bool CycleStarted;

    /// <summary>
    /// Whether Central Command already paid the salary subsidy of the current pay cycle.
    /// </summary>
    [ViewVariables]
    public bool SubsidyPaid;

    /// <summary>
    /// When the current pay cycle ends with a payday.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPayday;

    /// <summary>
    /// Wrong PINs in a row that lock the account.
    /// </summary>
    [DataField]
    public int MaxPinAttempts = 3;

    /// <summary>
    /// How many entries an account's history keeps. Older entries are dropped.
    /// </summary>
    [DataField]
    public int HistoryLength = 50;

    /// <summary>
    /// Minimum time between two transfers from the same account, against spam.
    /// </summary>
    [DataField]
    public TimeSpan TransferCooldown = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Stack spawned when cash is withdrawn and accepted when it is deposited.
    /// </summary>
    [DataField]
    public ProtoId<StackPrototype> Currency = "Credit";

    /// <summary>
    /// Bonuses and department contracts each department paid in the current pay cycle, for the limit on them.
    /// </summary>
    [ViewVariables]
    public Dictionary<ProtoId<CargoAccountPrototype>, int> BonusesPaid = new();

    /// <summary>
    /// Part of <see cref="BonusesPaid"/> each department got back in the same pay cycle, from withdrawn contracts.
    /// </summary>
    [ViewVariables]
    public Dictionary<ProtoId<CargoAccountPrototype>, int> BonusesRefunded = new();

    /// <summary>
    /// Number of the current pay cycle, to tell whether a refund comes back in the cycle the money left in.
    /// </summary>
    [ViewVariables]
    public int PayCycle;
}

/// <summary>
/// A crew member's account for this round.
/// </summary>
public sealed class PersonalBankAccount
{
    /// <summary>
    /// Six digit number, unique among all stations.
    /// </summary>
    [ViewVariables]
    public int Number;

    /// <summary>
    /// Character name at the time the account was opened.
    /// </summary>
    [ViewVariables]
    public string OwnerName = string.Empty;

    /// <summary>
    /// Mind of the owner, used to check on payday whether they are still alive and on the station.
    /// </summary>
    [ViewVariables]
    public EntityUid? Mind;

    /// <summary>
    /// The owner's general station record. Its job decides the salary, so a promotion at the ID console changes the pay.
    /// </summary>
    [ViewVariables]
    public StationRecordKey? RecordKey;

    /// <summary>
    /// Job the owner spawned with, used when the station record is gone.
    /// </summary>
    [ViewVariables]
    public ProtoId<JobPrototype>? SpawnJob;

    /// <summary>
    /// The ID card that currently opens this account.
    /// </summary>
    [ViewVariables]
    public EntityUid? Card;

    [ViewVariables]
    public int Balance;

    /// <summary>
    /// Four digits, kept as text so leading zeros stay.
    /// </summary>
    [ViewVariables]
    public string Pin = string.Empty;

    /// <summary>
    /// Wrong PINs since the last correct one or the last lockout.
    /// </summary>
    [ViewVariables]
    public int FailedPinAttempts;

    /// <summary>
    /// PIN operations are refused until this time.
    /// </summary>
    [ViewVariables]
    public TimeSpan LockedUntil;

    /// <summary>
    /// Set by the Head of Personnel on the accounting console. Multiplies the salary of the owner's job.
    /// </summary>
    [ViewVariables]
    public float SalaryMultiplier = 1f;

    /// <summary>
    /// A frozen account pays nothing and gets no salary; money can still come in.
    /// </summary>
    [ViewVariables]
    public bool Frozen;

    /// <summary>
    /// Salary advance still to be taken from the next paydays.
    /// </summary>
    [ViewVariables]
    public int AdvanceOwed;

    /// <summary>
    /// Next time a transfer from this account is allowed.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextTransfer;

    /// <summary>
    /// When the account was opened, used for the minimum time in the round before a payday.
    /// </summary>
    [ViewVariables]
    public TimeSpan OpenedAt;

    /// <summary>
    /// Oldest entries first.
    /// </summary>
    [ViewVariables]
    public List<PersonalBankTransaction> History = new();
}
