using Content.Shared._Polonium.Economy;
using Content.Shared.Containers.ItemSlots;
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
        _window.OnCardButton += () => SendMessage(new ItemSlotButtonPressedEvent(AccountingConsoleComponent.IdSlotId));
        _window.OnSelect += account => SendMessage(new AccountingConsoleSelectMessage(account));
        _window.OnSetMultiplier += (account, multiplier) => SendMessage(new AccountingConsoleSetMultiplierMessage(account, multiplier));
        _window.OnSetFrozen += (account, frozen) => SendMessage(new AccountingConsoleSetFrozenMessage(account, frozen));
        _window.OnAdvance += (account, amount) => SendMessage(new AccountingConsoleAdvanceMessage(account, amount));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is AccountingConsoleUiState consoleState)
            _window?.UpdateState(consoleState);
    }
}
