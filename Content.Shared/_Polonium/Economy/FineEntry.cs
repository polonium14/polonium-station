using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// An unpaid or expired fine as a PDA program shows it.
/// </summary>
[Serializable, NetSerializable]
public sealed class FineEntry
{
    /// <summary>
    /// Longest reason a fine can have.
    /// </summary>
    public const int MaxReasonLength = 100;

    public int Id;
    public int AccountNumber;

    /// <summary>
    /// Owner of the fined account.
    /// </summary>
    public string Name = string.Empty;

    public int Amount;
    public string Reason = string.Empty;

    /// <summary>
    /// Name on the ID card of whoever issued the fine.
    /// </summary>
    public string IssuedBy = string.Empty;

    /// <summary>
    /// Round time at which the fine was issued.
    /// </summary>
    public TimeSpan Time;

    /// <summary>
    /// Round time by which the fine must be paid, and at which an unpaid fine expires.
    /// </summary>
    public TimeSpan Deadline;

    /// <summary>
    /// Whether the viewer may cancel this fine: its issuer or the Head of Security.
    /// </summary>
    public bool CanCancel;
}
