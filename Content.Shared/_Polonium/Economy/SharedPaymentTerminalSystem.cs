using Content.Shared.Access.Systems;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// State of payment terminals. Payments themselves are checked and made on the server.
/// </summary>
public abstract partial class SharedPaymentTerminalSystem : EntitySystem
{
    [Dependency] private SharedIdCardSystem _idCard = default!;

    /// <summary>
    /// Account number of the ID card the user carries, or null without a card that opens an account.
    /// </summary>
    public int? GetCardAccount(EntityUid user)
    {
        if (!_idCard.TryFindIdCard(user, out var card) || !TryComp<BankCardComponent>(card, out var bankCard))
            return null;

        return bankCard.AccountNumber;
    }

    /// <summary>
    /// Makes the account the receiver of the terminal's payments.
    /// </summary>
    public void SetOwner(Entity<PaymentTerminalComponent> terminal, int account, string name)
    {
        terminal.Comp.OwnerAccount = account;
        terminal.Comp.OwnerName = name;
        terminal.Comp.Amount = 0;
        Dirty(terminal);
    }

    /// <summary>
    /// Unlinks the terminal, so the next card with a PIN can take it over.
    /// </summary>
    public void ClearOwner(Entity<PaymentTerminalComponent> terminal)
    {
        terminal.Comp.OwnerAccount = null;
        terminal.Comp.OwnerName = null;
        terminal.Comp.Amount = 0;
        Dirty(terminal);
    }

    /// <summary>
    /// Sets the amount the next customer pays.
    /// </summary>
    public void SetAmount(Entity<PaymentTerminalComponent> terminal, int amount)
    {
        terminal.Comp.Amount = amount;
        Dirty(terminal);
    }
}
