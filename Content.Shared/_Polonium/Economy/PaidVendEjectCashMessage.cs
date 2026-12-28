using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Gives the cash left in a paid vending machine back to whoever pressed the change button.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaidVendEjectCashMessage : BoundUserInterfaceMessage;
