using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

[Serializable, NetSerializable]
public enum AccountingConsoleUiKey : byte
{
    Key,
}

/// <summary>
/// One personal account as the accounting console lists it. Carries no PIN.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountingConsoleAccount
{
    public int Number;
    public string Name = string.Empty;
    public string Job = string.Empty;
    public int Balance;

    /// <summary>
    /// Salary per payday with the account's multiplier applied.
    /// </summary>
    public int Salary;

    /// <summary>
    /// Salary before the account's multiplier and before rounding. Times a multiplier, rounded, it is the salary
    /// the account would get with it.
    /// </summary>
    public float BaseSalary;

    public float Multiplier = 1f;
    public bool Frozen;
    public int AdvanceOwed;

    /// <summary>
    /// Paid by Central Command, so the salary and advances can't be changed here.
    /// </summary>
    public bool CentralCommandPaid;

    /// <summary>
    /// Opened by the ID card in the console, so the card holder can't change it.
    /// </summary>
    public bool Own;
}

[Serializable, NetSerializable]
public sealed class AccountingConsoleUiState(bool authorized, string? cardName) : BoundUserInterfaceState
{
    /// <summary>
    /// Whether the ID card in the slot passes the console's access reader.
    /// </summary>
    public readonly bool Authorized = authorized;

    /// <summary>
    /// Name of the ID card in the slot, or null if the slot is empty.
    /// </summary>
    public readonly string? CardName = cardName;

    /// <summary>
    /// The ID card in the slot, shown as an icon.
    /// </summary>
    public NetEntity? Card;

    /// <summary>
    /// Job title on the ID card in the slot.
    /// </summary>
    public string CardJob = string.Empty;

    /// <summary>
    /// An admin console that works without a card: the header shows its signature instead of a card.
    /// </summary>
    public bool NoCard;

    /// <summary>
    /// Why the last action failed, or null if it succeeded.
    /// </summary>
    public LocId? Error;

    public List<AccountingConsoleAccount> Accounts = new();
    public int? Selected;

    /// <summary>
    /// History of the selected account, newest first.
    /// </summary>
    public List<PersonalBankTransaction> History = new();

    public float MinMultiplier;
    public float MaxMultiplier;
    public float MultiplierStep;
}

[Serializable, NetSerializable]
public sealed class AccountingConsoleSelectMessage(int account) : BoundUserInterfaceMessage
{
    public readonly int Account = account;
}

[Serializable, NetSerializable]
public sealed class AccountingConsoleSetMultiplierMessage(int account, float multiplier) : BoundUserInterfaceMessage
{
    public readonly int Account = account;
    public readonly float Multiplier = multiplier;
}

[Serializable, NetSerializable]
public sealed class AccountingConsoleSetFrozenMessage(int account, bool frozen) : BoundUserInterfaceMessage
{
    public readonly int Account = account;
    public readonly bool Frozen = frozen;
}

[Serializable, NetSerializable]
public sealed class AccountingConsoleAdvanceMessage(int account, int amount) : BoundUserInterfaceMessage
{
    public readonly int Account = account;
    public readonly int Amount = amount;
}
