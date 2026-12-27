using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// One entry in a personal account's history.
/// </summary>
/// <param name="Time">Round time at which it happened.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Amount">Change of the balance, negative for money leaving the account.</param>
/// <param name="Counterparty">Name of the other side of a transfer, or the paying department's account name for salaries.</param>
/// <param name="Percent">For partial salaries, the share of the full salary that was paid.</param>
[Serializable, NetSerializable]
public readonly record struct PersonalBankTransaction(
    TimeSpan Time,
    PersonalBankTransactionKind Kind,
    int Amount,
    string? Counterparty = null,
    int Percent = 100);

[Serializable, NetSerializable]
public enum PersonalBankTransactionKind : byte
{
    Opened,
    Salary,
    SalaryMissed,
    TransferIn,
    TransferOut,
    CashDeposit,
    CashWithdrawal,
    CardLinked,
    PinLockout,
    AdminAdjustment,
    Purchase,
    PrivateOrder,
    SalaryChanged,
    Frozen,
    Unfrozen,
    Advance,
    AdvanceRepaid,
    FineIssued,
    FinePaid,
    FineCancelled,
    CardPayment,
    CardSale,
    FineExpired,
    AdminUnlock,
    IntakeBonus,
    Bonus,
    ContractPosted,
    ContractRefunded,
    ContractReward,
}
