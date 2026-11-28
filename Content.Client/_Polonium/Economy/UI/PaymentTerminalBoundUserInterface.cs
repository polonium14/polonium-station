using Content.Shared._Polonium.Economy;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Economy.UI;

[UsedImplicitly]
public sealed partial class PaymentTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPlayerManager _player = default!;

    [ViewVariables]
    private PaymentTerminalWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PaymentTerminalWindow>();
        _window.OnSetAmount += amount => SendMessage(new PaymentTerminalSetAmountMessage(amount));
        _window.OnLink += pin => SendMessage(new PaymentTerminalLinkMessage(pin));
        _window.OnUnlink += pin => SendMessage(new PaymentTerminalUnlinkMessage(pin));
        _window.OnPay += pin => SendMessage(new PaymentTerminalPayMessage(pin));
        Refresh();
    }

    /// <summary>
    /// Redraws the window from the terminal's networked state.
    /// </summary>
    public void Refresh()
    {
        if (_window == null || !EntMan.TryGetComponent(Owner, out PaymentTerminalComponent? terminal))
            return;

        var user = _player.LocalEntity;
        var account = user == null ? null : EntMan.System<PaymentTerminalSystem>().GetCardAccount(user.Value);
        _window.Update(terminal, account);
    }
}
