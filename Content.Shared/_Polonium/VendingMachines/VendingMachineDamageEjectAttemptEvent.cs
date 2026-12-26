namespace Content.Shared._Polonium.VendingMachines;

/// <summary>
/// Raised on a vending machine before damage throws items out of it: a hit that dispenses, or breaking it.
/// Cancel it to keep the items inside, for example in a machine where they have to be paid for.
/// </summary>
[ByRefEvent]
public record struct VendingMachineDamageEjectAttemptEvent
{
    /// <summary>
    /// Whether the items stay inside.
    /// </summary>
    public bool Cancelled;
}
