namespace Content.Server._Polonium.Economy;

/// <summary>
/// Round totals of a station's economy for the round end summary. Added to the station entity
/// on the first recorded payment; account histories keep too few entries to sum them at the end.
/// </summary>
[RegisterComponent, Access(typeof(EconomySummarySystem))]
public sealed partial class EconomySummaryComponent : Component
{
    /// <summary>
    /// Spesos counted for each total this round.
    /// </summary>
    [ViewVariables]
    public Dictionary<EconomyTotal, int> Totals = new();
}

public enum EconomyTotal : byte
{
    /// <summary>
    /// Salaries paid to personal accounts, by departments and by Central Command.
    /// </summary>
    Salaries,

    /// <summary>
    /// Paid from personal accounts in paid vending machines.
    /// </summary>
    Vending,

    /// <summary>
    /// Paid from personal accounts for private cargo orders.
    /// </summary>
    PrivateOrders,

    /// <summary>
    /// Paid through payment terminals.
    /// </summary>
    Terminals,

    /// <summary>
    /// Cash put into slot machines.
    /// </summary>
    SlotMachineStakes,

    /// <summary>
    /// Cash paid out by slot machines.
    /// </summary>
    SlotMachinePayouts,

    /// <summary>
    /// Cash paid by robot tourists in the restaurant and the bar.
    /// </summary>
    Tourists,
}
