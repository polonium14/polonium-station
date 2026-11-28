using Content.Shared.VendingMachines;

namespace Content.Shared._Polonium.VendingMachines;

/// <summary>
/// Raised on a vending machine right before it starts ejecting an item, after stock and state checks passed.
/// Cancel it to stop the vend, for example when the user can't pay.
/// </summary>
/// <param name="User">Who asked for the item, or null when the machine ejects on its own (wires, EMP).</param>
/// <param name="Item">Prototype of the item about to be ejected.</param>
/// <param name="Type">Inventory the item comes from.</param>
[ByRefEvent]
public record struct VendingMachineVendAttemptEvent(EntityUid? User, string Item, InventoryType Type)
{
    /// <summary>
    /// Whether the vend was stopped.
    /// </summary>
    public bool Cancelled;
}
