using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CartridgeLoader;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.CartridgeLoader.Cartridges;

[Serializable, NetSerializable]
public enum NanoBankStatus : byte
{
    /// <summary>
    /// The PDA holds no ID card.
    /// </summary>
    NoCard,

    /// <summary>
    /// The ID card in the PDA opens no account. An ATM links one to it.
    /// </summary>
    NoAccount,

    /// <summary>
    /// The ID card opens an account, but its PIN wasn't entered in this session yet. Only the owner,
    /// the account number and the balance are shown.
    /// </summary>
    Login,

    /// <summary>
    /// The PIN was entered: the whole account is open until the program closes or the card changes.
    /// </summary>
    Account,
}

/// <summary>
/// What the NanoBank program shows. Whoever holds the PDA with the card sees the owner, the account number and
/// the balance; the rest of the account and every action need the PIN, entered once per session.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankUiState(NanoBankStatus status) : BoundUserInterfaceState
{
    public readonly NanoBankStatus Status = status;

    /// <summary>
    /// Why the last action failed, or null if it succeeded.
    /// </summary>
    public LocId? Error;

    /// <summary>
    /// Station of the account, whose price multipliers set the private order prices.
    /// </summary>
    public NetEntity? Station;

    public int AccountNumber;
    public string OwnerName = string.Empty;
    public int Balance;

    /// <summary>
    /// Full salary per payday for the owner's current job, already multiplied.
    /// </summary>
    public int Salary;

    /// <summary>
    /// Round time of the next payday, or null before the first cycle starts.
    /// </summary>
    public TimeSpan? NextPayday;

    /// <summary>
    /// Round time until which PIN operations are refused, or null if the account isn't locked.
    /// </summary>
    public TimeSpan? LockedUntil;

    /// <summary>
    /// Wrong PINs that may still be entered before the account locks, shown after a wrong one.
    /// </summary>
    public int PinAttemptsLeft;

    /// <summary>
    /// The Head of Personnel froze the account, so it pays nothing and gets no salary.
    /// </summary>
    public bool Frozen;

    /// <summary>
    /// Salary advance still to be taken from the next paydays.
    /// </summary>
    public int AdvanceOwed;

    /// <summary>
    /// Unpaid fines of the account, newest first.
    /// </summary>
    public List<FineEntry> Fines = new();

    /// <summary>
    /// Newest entries first.
    /// </summary>
    public List<PersonalBankTransaction> History = new();

    /// <summary>
    /// The account number last looked up for a transfer.
    /// </summary>
    public int? RecipientNumber;

    /// <summary>
    /// Owner of <see cref="RecipientNumber"/>, or null if no such account exists.
    /// </summary>
    public string? RecipientName;

    /// <summary>
    /// Every unfinished contract on the station's board, newest first.
    /// </summary>
    public List<BankContractEntry> Contracts = new();

    /// <summary>
    /// The ID card can settle disputes over taken contracts.
    /// </summary>
    public bool Arbiter;

    /// <summary>
    /// Smallest reward of a new contract.
    /// </summary>
    public int ContractMinReward;

    /// <summary>
    /// Fee for posting a contract, as a fraction of its reward.
    /// </summary>
    public float ContractFee;
}

/// <summary>
/// Looks up the owner of an account before sending a transfer to it.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankLookupMessage(int accountNumber) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
}

/// <summary>
/// Opens the account of the ID card in the PDA until the program closes or the card changes.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankLoginMessage(string pin) : CartridgeMessageEvent
{
    public readonly string Pin = pin;
}

[Serializable, NetSerializable]
public sealed class NanoBankTransferMessage(int accountNumber, int amount) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
    public readonly int Amount = amount;
}

/// <summary>
/// Pays for a cargo product from the account and orders it to the trade station.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankOrderMessage(ProtoId<CargoProductPrototype> product, string reason) : CartridgeMessageEvent
{
    public readonly ProtoId<CargoProductPrototype> Product = product;
    public readonly string Reason = reason;
}

/// <summary>
/// Pays one of the account's fines.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankPayFineMessage(int fineId) : CartridgeMessageEvent
{
    public readonly int FineId = fineId;
}

/// <summary>
/// Posts a contract on the station's board. The reward and the fee leave the account at once.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankContractPostMessage(string title, string description, int reward) : CartridgeMessageEvent
{
    public readonly string Title = title;
    public readonly string Description = description;
    public readonly int Reward = reward;
}

[Serializable, NetSerializable]
public sealed class NanoBankContractActionMessage(int contract, int revision, BankContractAction action) : CartridgeMessageEvent
{
    public readonly int Contract = contract;

    /// <summary>
    /// Revision of the contract the PDA showed when the button was pressed.
    /// </summary>
    public readonly int Revision = revision;

    public readonly BankContractAction Action = action;
}
