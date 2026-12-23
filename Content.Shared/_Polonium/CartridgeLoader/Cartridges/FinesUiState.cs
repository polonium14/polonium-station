using Content.Shared._Polonium.Economy;
using Content.Shared.CartridgeLoader;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// What the Fines program shows. Without Security access on the ID card in the PDA it shows nothing.
/// </summary>
[Serializable, NetSerializable]
public sealed class FinesUiState(bool authorized) : BoundUserInterfaceState
{
    public readonly bool Authorized = authorized;

    /// <summary>
    /// Why the last action failed, or null if it succeeded.
    /// </summary>
    public LocId? Error;

    /// <summary>
    /// The account number last looked up for a fine.
    /// </summary>
    public int? LookupNumber;

    /// <summary>
    /// Owner of <see cref="LookupNumber"/>, or null if no such account exists.
    /// </summary>
    public string? LookupName;

    /// <summary>
    /// Highest fine for <see cref="LookupNumber"/>: one salary of its owner.
    /// </summary>
    public int LookupMaxAmount;

    /// <summary>
    /// Name on the ID card in the PDA, printed on a new fine as its issuer.
    /// </summary>
    public string IssuerName = string.Empty;

    /// <summary>
    /// Unpaid fines, newest first.
    /// </summary>
    public List<FineEntry> Fines = new();

    /// <summary>
    /// Fines that expired unpaid this round, newest deadline first.
    /// </summary>
    public List<FineEntry> ExpiredFines = new();

    /// <summary>
    /// Every personal account, sorted by name, to find who to fine by name instead of by number.
    /// </summary>
    public List<FinesAccountEntry> Accounts = new();
}

/// <summary>
/// One account the fines program can search for.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct FinesAccountEntry(int Number, string Name, string Job);

/// <summary>
/// Looks up the owner of an account and its highest fine before issuing one.
/// </summary>
[Serializable, NetSerializable]
public sealed class FinesLookupMessage(int accountNumber) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
}

[Serializable, NetSerializable]
public sealed class FinesIssueMessage(int accountNumber, int amount, string reason) : CartridgeMessageEvent
{
    public readonly int AccountNumber = accountNumber;
    public readonly int Amount = amount;
    public readonly string Reason = reason;
}

[Serializable, NetSerializable]
public sealed class FinesCancelMessage(int fineId) : CartridgeMessageEvent
{
    public readonly int FineId = fineId;
}
