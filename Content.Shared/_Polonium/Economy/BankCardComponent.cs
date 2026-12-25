using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Marks an ID card as the key to a personal bank account. Only the account number is stored here,
/// the balance and PIN stay on the server.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(BankCardSystem))]
public sealed partial class BankCardComponent : Component
{
    /// <summary>
    /// Number of the account this card opens.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int AccountNumber;
}
