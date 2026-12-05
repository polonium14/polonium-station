using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

[Serializable, NetSerializable]
public enum AtmUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum AtmStatus : byte
{
    /// <summary>
    /// The slot is empty.
    /// </summary>
    NoCard,

    /// <summary>
    /// The card in the slot opens no account, so the ATM offers to link one to it.
    /// </summary>
    NoAccount,

    /// <summary>
    /// The card opens an account, but its PIN wasn't entered yet. While wrong PINs lock the account,
    /// the ATM keeps the card.
    /// </summary>
    Locked,

    /// <summary>
    /// The PIN was entered: the session is open until the card comes back or the window closes.
    /// </summary>
    Unlocked,
}

/// <summary>
/// What the ATM shows. Balance, fines and history are sent only once the PIN was entered.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmUiState(AtmStatus status, string? cardName) : BoundUserInterfaceState
{
    public readonly AtmStatus Status = status;

    /// <summary>
    /// Name of the card in the slot, or null if the slot is empty.
    /// </summary>
    public readonly string? CardName = cardName;

    /// <summary>
    /// Why the last action failed, or null if it succeeded.
    /// </summary>
    public LocId? Error;

    public int AccountNumber;
    public string OwnerName = string.Empty;
    public int Balance;

    /// <summary>
    /// Round time until which wrong PINs lock the account and the ATM keeps the card, or null if it isn't locked.
    /// </summary>
    public TimeSpan? LockedUntil;

    /// <summary>
    /// Wrong PINs that may still be entered before the account locks, shown after a wrong one.
    /// </summary>
    public int PinAttemptsLeft;

    /// <summary>
    /// The Head of Personnel froze the account, so no cash can be withdrawn.
    /// </summary>
    public bool Frozen;

    public List<int> WithdrawPresets = new();

    /// <summary>
    /// Unpaid fines of the account, newest first.
    /// </summary>
    public List<FineEntry> Fines = new();

    /// <summary>
    /// Newest entries first.
    /// </summary>
    public List<PersonalBankTransaction> History = new();
}

/// <summary>
/// Opens a session for the card in the slot with its PIN.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmUnlockMessage(string pin) : BoundUserInterfaceMessage
{
    public readonly string Pin = pin;
}

[Serializable, NetSerializable]
public sealed class AtmWithdrawMessage(int amount) : BoundUserInterfaceMessage
{
    public readonly int Amount = amount;
}

/// <summary>
/// Links an account to the card in the slot, for example after the old card was lost.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmLinkMessage(int accountNumber, string pin) : BoundUserInterfaceMessage
{
    public readonly int AccountNumber = accountNumber;
    public readonly string Pin = pin;
}

/// <summary>
/// Ends the session and gives the card back into the user's hands: "Cancel" before the PIN,
/// "End transaction" after it. Refused while the ATM keeps the card after wrong PINs.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmEjectMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class AtmPayFineMessage(int fineId) : BoundUserInterfaceMessage
{
    public readonly int FineId = fineId;
}
