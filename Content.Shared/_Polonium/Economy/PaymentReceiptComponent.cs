using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// A receipt a payment terminal printed after a payment. It never changes after printing.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PaymentReceiptComponent : Component
{
    /// <summary>
    /// Number of the payment on the terminal that printed it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Number;

    [DataField, AutoNetworkedField]
    public int Amount;

    /// <summary>
    /// Owner of the account that received the money.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Seller = string.Empty;

    /// <summary>
    /// Owner of the account that paid.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Customer = string.Empty;

    /// <summary>
    /// Round time of the payment.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Time;
}

[Serializable, NetSerializable]
public enum PaymentReceiptUiKey : byte
{
    Key,
}
