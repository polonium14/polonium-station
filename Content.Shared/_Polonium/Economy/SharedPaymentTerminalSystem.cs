namespace Content.Shared._Polonium.Economy;

/// <summary>
/// State of payment terminals. Payments themselves are checked and made on the server.
/// </summary>
public abstract partial class SharedPaymentTerminalSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    /// <summary>
    /// Makes the account the receiver of the terminal's payments.
    /// </summary>
    public void SetOwner(Entity<PaymentTerminalComponent> terminal, int account, string name)
    {
        terminal.Comp.OwnerAccount = account;
        terminal.Comp.OwnerName = name;
        Reset(terminal);
    }

    /// <summary>
    /// Unlinks the terminal, so the next card with a PIN can take it over.
    /// </summary>
    public void ClearOwner(Entity<PaymentTerminalComponent> terminal)
    {
        terminal.Comp.OwnerAccount = null;
        terminal.Comp.OwnerName = null;
        Reset(terminal);
    }

    /// <summary>
    /// Drops whatever the terminal was doing and waits for an amount, or for a card to link it to.
    /// </summary>
    public void Reset(Entity<PaymentTerminalComponent> terminal, LocId? error = null)
    {
        terminal.Comp.Amount = 0;
        SetStage(terminal, PaymentTerminalStage.Idle, error);
    }

    /// <summary>
    /// Waits for a card to pay the amount.
    /// </summary>
    public void SetAmount(Entity<PaymentTerminalComponent> terminal, int amount, LocId? error = null)
    {
        terminal.Comp.Amount = amount;
        SetStage(terminal, PaymentTerminalStage.AwaitingCard, error);
    }

    /// <summary>
    /// Waits for the PIN of the card the customer tapped.
    /// </summary>
    public void SetCustomer(Entity<PaymentTerminalComponent> terminal,
        PaymentTerminalStage stage,
        EntityUid customer,
        int account,
        string name)
    {
        SetStage(terminal, stage);
        terminal.Comp.Customer = customer;
        terminal.Comp.CustomerAccount = account;
        terminal.Comp.CustomerName = name;
    }

    /// <summary>
    /// Shows that the payment went through, until the next amount. The customer's name stays on the screen.
    /// </summary>
    public void SetPaid(Entity<PaymentTerminalComponent> terminal)
    {
        var name = terminal.Comp.CustomerName;
        terminal.Comp.Payments++;
        SetStage(terminal, PaymentTerminalStage.Paid);
        terminal.Comp.CustomerName = name;
    }

    /// <summary>
    /// Shows why the PIN was refused, while still waiting for it.
    /// </summary>
    public void SetError(Entity<PaymentTerminalComponent> terminal, LocId error)
    {
        terminal.Comp.Error = error;
        Dirty(terminal);
        UpdateScreen(terminal);
    }

    /// <summary>
    /// Moves to the stage and forgets the tapped card, the step it belonged to is over.
    /// </summary>
    public void SetStage(Entity<PaymentTerminalComponent> terminal, PaymentTerminalStage stage, LocId? error = null)
    {
        terminal.Comp.Stage = stage;
        terminal.Comp.Error = error;
        terminal.Comp.Customer = null;
        terminal.Comp.CustomerAccount = null;
        terminal.Comp.CustomerName = null;
        Dirty(terminal);
        UpdateScreen(terminal);
    }

    private void UpdateScreen(Entity<PaymentTerminalComponent> terminal)
    {
        var screen = terminal.Comp.Error != null
            ? PaymentTerminalScreen.Error
            : terminal.Comp.Stage switch
            {
                PaymentTerminalStage.Idle => PaymentTerminalScreen.Idle,
                PaymentTerminalStage.Paid => PaymentTerminalScreen.Paid,
                _ => PaymentTerminalScreen.Waiting,
            };

        _appearance.SetData(terminal, PaymentTerminalVisuals.Screen, screen);
    }
}
