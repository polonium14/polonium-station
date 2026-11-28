using Content.Client._Polonium.Economy.UI;
using Content.Shared._Polonium.Economy;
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
    }

    private void OnAfterState(Entity<PaymentTerminalComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (_ui.TryGetOpenUi<PaymentTerminalBoundUserInterface>(ent.Owner, PaymentTerminalUiKey.Key, out var bui))
            bui.Refresh();
    }
}
