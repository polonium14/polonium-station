namespace Content.Server._Polonium.Economy;

/// <summary>
/// Raised on a vending machine right after it spawned an item it vends or throws out.
/// </summary>
/// <param name="Item">The spawned item, with its containers already filled.</param>
[ByRefEvent]
public readonly record struct VendingMachineItemSpawnedEvent(EntityUid Item);
