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
    /// Account whose details and history the console shows. Only the server sets it.
    /// </summary>
    [ViewVariables]
    public int? SelectedAccount;
}
