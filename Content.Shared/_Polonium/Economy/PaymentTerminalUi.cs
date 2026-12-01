using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

[Serializable, NetSerializable]
public enum PaymentTerminalUiKey : byte
{
    Key,
}

/// <summary>
/// Starts a payment of the amount, or replaces the amount while no card is tapped yet.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalSetAmountMessage(int amount) : BoundUserInterfaceMessage
{
    public readonly int Amount = amount;
}

/// <summary>
/// The holder of the tapped card enters its PIN: to pay, to link the terminal or to unlink it.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalPinMessage(string pin) : BoundUserInterfaceMessage
{
    public readonly string Pin = pin;
}

/// <summary>
/// Drops the current payment, linking or unlinking and goes back to idle.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalCancelMessage : BoundUserInterfaceMessage;

/// <summary>
/// Asks for the owner's card and PIN to unlink the terminal.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalUnlinkMessage : BoundUserInterfaceMessage;

/// <summary>
/// Unlinking the terminal with a tool finished.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class PaymentTerminalResetDoAfterEvent : SimpleDoAfterEvent;
