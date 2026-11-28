using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

[Serializable, NetSerializable]
public enum PaymentTerminalUiKey : byte
{
    Key,
}

/// <summary>
/// The owner sets the amount the next customer pays.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalSetAmountMessage(int amount) : BoundUserInterfaceMessage
{
    public readonly int Amount = amount;
}

/// <summary>
/// Links an unlinked terminal to the account of the user's ID card.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalLinkMessage(string pin) : BoundUserInterfaceMessage
{
    public readonly string Pin = pin;
}

/// <summary>
/// The owner unlinks the terminal from their account.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalUnlinkMessage(string pin) : BoundUserInterfaceMessage
{
    public readonly string Pin = pin;
}

/// <summary>
/// A customer pays the set amount from the account of their ID card.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaymentTerminalPayMessage(string pin) : BoundUserInterfaceMessage
{
    public readonly string Pin = pin;
}

/// <summary>
/// Unlinking the terminal with a tool finished.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class PaymentTerminalResetDoAfterEvent : SimpleDoAfterEvent;
