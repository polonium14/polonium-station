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

    /// <summary>
    /// The department paying the salary is managed by the card in the console, so the salary and advances
    /// can be changed here.
    /// </summary>
    public bool CanManageSalary;

    /// <summary>
    /// Name of the department that would pay a bonus from this console, or null if none can.
    /// </summary>
    public string? BonusDepartment;

    /// <summary>
    /// How much that department can still pay in bonuses and contracts in this pay cycle.
    /// </summary>
    public int BonusLimit;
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

    /// <summary>
    /// The card manages every account, not only one department, so it can also freeze accounts.
    /// </summary>
    public bool FullAccess;

    /// <summary>
    /// The card or the user has full access, so accounts can be frozen, even if the console lists one department.
    /// </summary>
    public bool CanFreeze;

    /// <summary>
    /// Departments the card manages, as shown in the header. Empty with full access.
    /// </summary>
    public string Departments = string.Empty;

    /// <summary>
    /// The department's unfinished contracts, newest first. Only on a department request console.
    /// </summary>
    public List<BankContractEntry> Contracts = new();

    /// <summary>
    /// How much the console's department can still pay in bonuses and contracts in this pay cycle.
    /// </summary>
    public int DepartmentLimit;

    /// <summary>
    /// Smallest reward of a new contract.
    /// </summary>
    public int ContractMinReward;

    /// <summary>
    /// Fee for posting a contract, as a fraction of its reward.
    /// </summary>
    public float ContractFee;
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

/// <summary>
/// Pays a one-off bonus from the department's money.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountingConsoleBonusMessage(int account, int amount) : BoundUserInterfaceMessage
{
    public readonly int Account = account;
    public readonly int Amount = amount;
}

/// <summary>
/// Posts a contract for the console's department, paid from the department's account.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountingConsoleContractPostMessage(string title, string description, int reward) : BoundUserInterfaceMessage
{
    public readonly string Title = title;
    public readonly string Description = description;
    public readonly int Reward = reward;
}

/// <summary>
/// Withdraws an open contract of the console's department or confirms a taken one.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountingConsoleContractActionMessage(int contract, int revision, BankContractAction action) : BoundUserInterfaceMessage
{
    public readonly int Contract = contract;
    public readonly int Revision = revision;
    public readonly BankContractAction Action = action;
}

/// <summary>
/// The accounts tab of a request console for one user. Each user sees their own accounts there, because their own
/// ID decides, so it goes to each of them separately instead of as the interface's state.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountingConsoleStateMessage(AccountingConsoleUiState state) : BoundUserInterfaceMessage
{
    public readonly AccountingConsoleUiState State = state;
}

/// <summary>
/// Asks again for the accounts tab of a request console, when the user's access changed while it was open.
/// </summary>
[Serializable, NetSerializable]
public sealed class AccountingConsoleRefreshMessage : BoundUserInterfaceMessage;
