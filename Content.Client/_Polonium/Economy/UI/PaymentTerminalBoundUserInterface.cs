using Content.Shared._Polonium.Economy;
using Content.Shared.Hands.EntitySystems;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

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
        _window.OnPin += pin => SendMessage(new PaymentTerminalPinMessage(pin));
        _window.OnCancel += () => SendMessage(new PaymentTerminalCancelMessage());
        _window.OnUnlink += () => SendMessage(new PaymentTerminalUnlinkMessage());
        _window.OnKeyPress += PlayKeySound;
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
        var holding = user != null && EntMan.System<SharedHandsSystem>().IsHolding(user.Value, Owner);
        _window.Update(terminal, user, holding);
    }

    /// <summary>
    /// Only the user hears the keys, so nobody around counts the digits of a PIN.
    /// </summary>
    private void PlayKeySound()
    {
        if (EntMan.TryGetComponent(Owner, out PaymentTerminalComponent? terminal))
            EntMan.System<SharedAudioSystem>().PlayEntity(terminal.KeySound, Filter.Local(), Owner, false);
    }
}
