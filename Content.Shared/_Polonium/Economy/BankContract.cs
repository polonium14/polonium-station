using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Limits of contracts on the NanoBank contract board, shared so the PDA checks the same lengths as the server.
/// </summary>
public static class BankContracts
{
    public const int MaxTitleLength = 50;
    public const int MaxDescriptionLength = 200;
}

[Serializable, NetSerializable]
public enum BankContractStatus : byte
{
    /// <summary>
    /// Waits for someone to take it.
    /// </summary>
    Open,

    /// <summary>
    /// Someone took it and is working on it.
    /// </summary>
    Taken,
}

/// <summary>
/// What can be done with a contract from the PDA.
/// </summary>
[Serializable, NetSerializable]
public enum BankContractAction : byte
{
    /// <summary>
    /// The poster withdraws an open contract, or one taken long ago, and gets the reward back.
    /// </summary>
    Cancel,

    /// <summary>
    /// Someone else takes an open contract.
    /// </summary>
    Take,

    /// <summary>
    /// Whoever took the contract gives it up, so it is open again.
    /// </summary>
    Abandon,

    /// <summary>
    /// The poster confirms the work is done and the reward goes to whoever took it.
    /// </summary>
    Confirm,

    /// <summary>
    /// The arbiter settles a dispute by paying whoever took the contract.
    /// </summary>
    PayTaker,

    /// <summary>
    /// The arbiter settles a dispute by giving the reward back to the poster.
    /// </summary>
    RefundPoster,
}

/// <summary>
/// One contract as a PDA or a request console shows it.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankContractEntry
{
    public int Id;
    public string Title = string.Empty;
    public string Description = string.Empty;
    public int Reward;
    public string PosterName = string.Empty;
    public string? TakerName;
    public BankContractStatus Status;

    /// <summary>
    /// Round time from which the poster can withdraw the taken contract, or null while it is open.
    /// </summary>
    public TimeSpan? WithdrawableAt;

    /// <summary>
    /// Sent back with an action, so the server can refuse it when the contract changed in the meantime.
    /// </summary>
    public int Revision;

    /// <summary>
    /// Posted from the account looking at it.
    /// </summary>
    public bool Mine;

    /// <summary>
    /// Taken by the account looking at it.
    /// </summary>
    public bool TakenByMe;
}
