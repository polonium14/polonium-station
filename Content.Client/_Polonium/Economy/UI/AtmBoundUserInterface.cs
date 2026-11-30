using Content.Shared._Polonium.Economy;
using Content.Shared.Containers.ItemSlots;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Economy.UI;

[UsedImplicitly]
public sealed partial class AtmBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private AtmWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<AtmWindow>();
        _window.OnInsertCard += () => SendMessage(new ItemSlotButtonPressedEvent(AtmComponent.CardSlotId));
        _window.OnEject += pin => SendMessage(new AtmEjectMessage(pin));
        _window.OnUnlock += pin => SendMessage(new AtmUnlockMessage(pin));
        _window.OnWithdraw += amount => SendMessage(new AtmWithdrawMessage(amount));
        _window.OnLink += (number, pin) => SendMessage(new AtmLinkMessage(number, pin));
        _window.OnPayFine += fine => SendMessage(new AtmPayFineMessage(fine));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is AtmUiState atmState)
            _window?.UpdateState(atmState);
    }
}
