using Content.Client.Cargo.UI;
using Content.Shared._Polonium.Economy; // Polonium
using Content.Shared.Cargo.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Cargo.BUI;

[UsedImplicitly]
public sealed class FundingAllocationConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private FundingAllocationMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<FundingAllocationMenu>();

        _menu.OnSavePressed += (dicts, primary, lockbox) =>
        {
            SendMessage(new SetFundingAllocationBuiMessage(dicts, primary, lockbox));
        };

        // Polonium: the accounts tab
        _menu.SetOwner(Owner);
        _menu.AccountsPanel.SendMessagesWith(SendMessage);
        _menu.OnAccountsRefresh += () => SendMessage(new AccountingConsoleRefreshMessage());
        // Polonium end
    }

    // Polonium: each user gets their own accounts, so they come as a message instead of the state
    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is AccountingConsoleStateMessage accounts)
            _menu?.AccountsPanel.UpdateState(accounts.State);
    }
    // Polonium end

    protected override void UpdateState(BoundUserInterfaceState message)
    {
        base.UpdateState(message);

        if (message is not FundingAllocationConsoleBuiState state)
            return;

        _menu?.Update(state);
    }
}
