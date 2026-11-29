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
    /// The ID card in the PDA opens no account, so the program offers to link one.
    /// </summary>
    NoAccount,

    /// <summary>
    /// The ID card opens an account.
    /// </summary>
    Account,
}

/// <summary>
/// What the NanoBank program shows. Whoever holds the PDA with the card sees the balance and history,
/// while the PIN guards money leaving the account.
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
}

/// <summary>
/// Looks up the owner of an account before sending a transfer to it.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankLookupMessage(int accountNumber) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
}

[Serializable, NetSerializable]
public sealed class NanoBankTransferMessage(int accountNumber, int amount, string pin) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
    public readonly int Amount = amount;
    public readonly string Pin = pin;
}

[Serializable, NetSerializable]
public sealed class NanoBankWithdrawMessage(int amount, string pin) : CartridgeMessageEvent
{
    public readonly int Amount = amount;
    public readonly string Pin = pin;
}

/// <summary>
/// Links an account to the ID card in the PDA, for example after the old card was lost.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankLinkMessage(int accountNumber, string pin) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
    public readonly string Pin = pin;
}

/// <summary>
/// Pays for a cargo product from the account and orders it to the trade station.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankOrderMessage(ProtoId<CargoProductPrototype> product, string reason, string pin) : CartridgeMessageEvent
{
    public readonly ProtoId<CargoProductPrototype> Product = product;
    public readonly string Reason = reason;
    public readonly string Pin = pin;
}

/// <summary>
/// Pays one of the account's fines.
/// </summary>
[Serializable, NetSerializable]
public sealed class NanoBankPayFineMessage(int fineId, string pin) : CartridgeMessageEvent
{
    public readonly int FineId = fineId;
    public readonly string Pin = pin;
}
