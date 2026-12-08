using Content.Shared.Containers.ItemSlots;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// The Head of Personnel's console for personal accounts: salary multipliers, freezing and salary advances.
/// It works only with an ID card in its slot that passes the console's access reader.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedAccountingConsoleSystem))]
public sealed partial class AccountingConsoleComponent : Component
{
    public const string IdSlotId = "AccountingConsole-id";

    /// <summary>
    /// Slot for the ID card that authorizes the changes.
    /// </summary>
    [DataField]
    public ItemSlot IdSlot = new();

    /// <summary>
    /// Lowest salary multiplier the console can set.
    /// </summary>
    [DataField]
    public float MinMultiplier = 0.5f;

    /// <summary>
    /// Highest salary multiplier the console can set.
    /// </summary>
    [DataField]
    public float MaxMultiplier = 1.5f;

    /// <summary>
    /// Step between salary multipliers.
    /// </summary>
    [DataField]
    public float MultiplierStep = 0.1f;

    /// <summary>
    /// Set on admin consoles: they need no ID card and have no card slot, list the accounts of every station
    /// wherever they stand, and sign changes in the account history with this text.
    /// </summary>
    [DataField]
    public LocId? AdminSignature;

    /// <summary>
    /// Account whose details and history the console shows. Only the server sets it.
    /// </summary>
    [ViewVariables]
    public int? SelectedAccount;
}
