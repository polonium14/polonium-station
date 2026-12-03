using Content.Shared._Polonium.Economy;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Unpaid fines of a station's crew. Added to the station entity with the first fine.
/// </summary>
[RegisterComponent, Access(typeof(FineSystem))]
public sealed partial class FinesComponent : Component
{
    /// <summary>
    /// Unpaid fines by fine number. Paid and cancelled fines are removed; the account history keeps them.
    /// </summary>
    [ViewVariables]
    public Dictionary<int, Fine> Fines = new();

    /// <summary>
    /// Fines that expired unpaid this round, oldest first, so Security can still see who didn't pay.
    /// </summary>
    [ViewVariables]
    public List<Fine> Expired = new();

    /// <summary>
    /// Number of the next fine.
    /// </summary>
    [ViewVariables]
    public int NextId = 1;
}

public sealed class Fine
{
    public int Id;
    public int AccountNumber;
    public int Amount;
    public string Reason = string.Empty;
    public string IssuedBy = string.Empty;

    /// <summary>
    /// Account of the ID card the fine was issued with, so its issuer can cancel it, or null if the card opens none.
    /// </summary>
    public int? IssuerAccount;

    /// <summary>
    /// Round time at which the fine was issued.
    /// </summary>
    public TimeSpan Time;

    /// <summary>
    /// Round time by which the fine must be paid, as programs and the ticket show it.
    /// </summary>
    public TimeSpan Deadline;

    /// <summary>
    /// Game time at which the fine expires if it is still unpaid.
    /// </summary>
    public TimeSpan ExpiresAt;
}
