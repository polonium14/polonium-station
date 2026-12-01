using Content.Shared.Tools;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// A handheld card terminal. Anyone holding it types an amount, a customer taps their ID card or PDA on it and
/// enters the PIN of that card. The money goes to the personal account the terminal is linked to.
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
    /// What the terminal is doing right now.
    /// </summary>
    [DataField, AutoNetworkedField]
    public PaymentTerminalStage Stage = PaymentTerminalStage.Idle;

    /// <summary>
    /// Amount of the current payment, or of the last one while <see cref="Stage"/> is
    /// <see cref="PaymentTerminalStage.Paid"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Amount;

    /// <summary>
    /// Who tapped the card the terminal waits a PIN for. Only they can enter it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Customer;

    /// <summary>
    /// Owner of the tapped card's account, shown to everyone looking at the terminal.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string? CustomerName;

    /// <summary>
    /// Account of the tapped card. Only the server needs it.
    /// </summary>
    [DataField]
    public int? CustomerAccount;

    /// <summary>
    /// Why the last attempt failed, shown on the screen until the next step.
    /// </summary>
    [DataField, AutoNetworkedField]
    public LocId? Error;

    /// <summary>
    /// Payments made with this terminal, printed as the receipt number.
    /// </summary>
    [DataField]
    public int Payments;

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

    /// <summary>
    /// Receipt printed after every payment.
    /// </summary>
    [DataField]
    public EntProtoId ReceiptPrototype = "PaymentReceipt";

    /// <summary>
    /// Played to the user on every key press.
    /// </summary>
    [DataField]
    public SoundSpecifier KeySound = new SoundPathSpecifier("/Audio/Machines/Nuke/general_beep.ogg");

    /// <summary>
    /// Played around the terminal after a payment.
    /// </summary>
    [DataField]
    public SoundSpecifier PaidSound = new SoundPathSpecifier("/Audio/Effects/kaching.ogg");

    /// <summary>
    /// Played around the terminal when a payment or a PIN fails.
    /// </summary>
    [DataField]
    public SoundSpecifier ErrorSound = new SoundPathSpecifier("/Audio/Machines/buzz-two.ogg");

    /// <summary>
    /// Played when the receipt comes out.
    /// </summary>
    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/short_print_and_rip.ogg");
}

/// <summary>
/// Steps of a payment, and of linking and unlinking the terminal, which work the same way.
/// </summary>
[Serializable, NetSerializable]
public enum PaymentTerminalStage : byte
{
    /// <summary>
    /// Linked: waiting for an amount. Not linked: waiting for a card to link it to.
    /// </summary>
    Idle,

    /// <summary>
    /// An amount is set; the next tapped card pays it.
    /// </summary>
    AwaitingCard,

    /// <summary>
    /// A card is tapped; its holder enters the PIN to pay.
    /// </summary>
    AwaitingPin,

    /// <summary>
    /// The last payment went through. Stays until someone types a new amount.
    /// </summary>
    Paid,

    /// <summary>
    /// A card is tapped on an unlinked terminal; its holder enters the PIN to link it.
    /// </summary>
    LinkPin,

    /// <summary>
    /// Unlinking was asked for; waiting for the owner's card.
    /// </summary>
    UnlinkCard,

    /// <summary>
    /// The owner's card is tapped; its holder enters the PIN to unlink.
    /// </summary>
    UnlinkPin,
}

[Serializable, NetSerializable]
public enum PaymentTerminalVisuals : byte
{
    Screen,
}

/// <summary>
/// What the screen on the terminal's sprite shows, so others can tell from afar that it waits for a payment.
/// </summary>
[Serializable, NetSerializable]
public enum PaymentTerminalScreen : byte
{
    Idle,
    Waiting,
    Paid,
    Error,
}

[Serializable, NetSerializable]
public enum PaymentTerminalVisualLayers : byte
{
    Screen,
}
