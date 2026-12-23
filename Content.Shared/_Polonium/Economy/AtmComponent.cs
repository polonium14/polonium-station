using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// An ATM, the only place where cash leaves or enters personal accounts. One person at a time uses it: whoever
/// has its window open. The ID card in its slot picks the account and the PIN opens a session. The card can't be
/// pulled out by hand; the ATM gives it back when asked, drops it when its user walks away, and keeps it while
/// wrong PINs lock the account.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(SharedAtmSystem))]
public sealed partial class AtmComponent : Component
{
    public const string CardSlotId = "Atm-card";

    /// <summary>
    /// Slot for the ID card whose account the ATM serves. It stays locked while a card is inside.
    /// </summary>
    [DataField]
    public ItemSlot CardSlot = new();

    /// <summary>
    /// Amounts offered as one-click withdrawals.
    /// </summary>
    [DataField]
    public List<int> WithdrawPresets = new() { 50, 100, 200, 500 };

    /// <summary>
    /// Played when cash comes out or goes in, the same as on the cargo console.
    /// </summary>
    [DataField]
    public SoundSpecifier CashSound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");

    /// <summary>
    /// How long the cash printing animation runs after a withdrawal.
    /// </summary>
    [DataField]
    public TimeSpan PrintDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Heavy damage broke the ATM; it refuses everything until repaired.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Broken;

    /// <summary>
    /// The card whose PIN was entered in this session. Only the server sets it; the card coming out or the window
    /// closing ends the session.
    /// </summary>
    [ViewVariables]
    public EntityUid? UnlockedCard;
}

[Serializable, NetSerializable]
public enum AtmVisuals : byte
{
    Broken,

    /// <summary>
    /// Cash is coming out right now.
    /// </summary>
    Printing,
}

[Serializable, NetSerializable]
public enum AtmVisualLayers : byte
{
    Screen,
    Printing,
}
