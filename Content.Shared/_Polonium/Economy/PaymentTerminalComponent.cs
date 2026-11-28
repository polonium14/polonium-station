using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// A handheld card terminal. Its owner sets an amount, a customer uses their ID card on it and pays with the PIN.
/// The money goes to the owner's personal account.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), Access(typeof(SharedPaymentTerminalSystem))]
public sealed partial class PaymentTerminalComponent : Component
{
    /// <summary>
    /// Personal account that receives the payments, or null while nobody has linked the terminal.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int? OwnerAccount;

    /// <summary>
    /// Name on the owner's account, shown to customers before they pay.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string? OwnerName;

    /// <summary>
    /// Amount the next customer pays. Reset to 0 after every payment.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Amount;

    /// <summary>
    /// Largest amount one payment can take.
    /// </summary>
    [DataField]
    public int MaxAmount = 1000;

    /// <summary>
    /// How long it takes to unlink the terminal from its owner with a tool, without the owner's PIN.
    /// </summary>
    [DataField]
    public TimeSpan ResetDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Tool quality that unlinks the terminal.
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> ResetQuality = "Pulsing";
}
