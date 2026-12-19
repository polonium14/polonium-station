using Content.Shared._Polonium.Economy;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Economy.UI;

[UsedImplicitly]
public sealed partial class AccountingConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private AccountingConsoleWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<AccountingConsoleWindow>();
        _window.SetOwner(Owner);
        _window.Panel.SendMessagesWith(SendMessage);
        _window.OnAccessChanged += () => SendMessage(new AccountingConsoleRefreshMessage());
    }

    // Each user gets their own accounts, so they come as a message instead of the state.
    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is AccountingConsoleStateMessage accounts)
            _window?.Panel.UpdateState(accounts.State);
    }
}
