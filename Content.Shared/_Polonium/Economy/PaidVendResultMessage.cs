using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Tells the buyer, and only the buyer, whether their paid vend went through. The keypad waits for it instead of
/// guessing from the machine's eject state, which another customer's purchase changes too.
/// </summary>
[Serializable, NetSerializable]
public sealed class PaidVendResultMessage(bool paid) : BoundUserInterfaceMessage
{
    public readonly bool Paid = paid;
}
