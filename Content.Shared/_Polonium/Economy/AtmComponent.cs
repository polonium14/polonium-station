using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// An ATM, the only place where cash leaves or enters personal accounts. The ID card in its slot picks
/// the account; one correct PIN unlocks it until the card comes out, and only the PIN gets the card back.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(SharedAtmSystem))]
public sealed partial class AtmComponent : Component
{
    public const string CardSlotId = "Atm-card";

    /// <summary>
    /// Slot for the ID card whose account the ATM serves. It stays locked while the card opens an account.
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
    /// The card that was unlocked with its PIN. Only the server sets it, and taking the card out clears it.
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
