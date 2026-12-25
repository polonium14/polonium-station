using Content.Client._Polonium.Economy.UI;
using Content.Shared._Polonium.Economy;
using Content.Shared.Hands;
using Robust.Shared.GameStates;

namespace Content.Client._Polonium.Economy;

/// <inheritdoc/>
public sealed partial class PaymentTerminalSystem : SharedPaymentTerminalSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaymentTerminalComponent, AfterAutoHandleStateEvent>(OnAfterState);
        // Only whoever holds the terminal types the amount, so picking it up or putting it down redraws the keypad.
        SubscribeLocalEvent<PaymentTerminalComponent, GotEquippedHandEvent>(OnEquippedHand);
        SubscribeLocalEvent<PaymentTerminalComponent, GotUnequippedHandEvent>(OnUnequippedHand);
    }

    private void OnAfterState(Entity<PaymentTerminalComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    private void OnEquippedHand(Entity<PaymentTerminalComponent> ent, ref GotEquippedHandEvent args)
    {
        Refresh(ent);
    }

    private void OnUnequippedHand(Entity<PaymentTerminalComponent> ent, ref GotUnequippedHandEvent args)
    {
        Refresh(ent);
    }

    private void Refresh(Entity<PaymentTerminalComponent> ent)
    {
        if (_ui.TryGetOpenUi<PaymentTerminalBoundUserInterface>(ent.Owner, PaymentTerminalUiKey.Key, out var bui))
            bui.Refresh();
    }
}
