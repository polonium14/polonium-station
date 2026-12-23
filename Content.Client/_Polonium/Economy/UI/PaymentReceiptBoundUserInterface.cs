using Content.Shared._Polonium.Economy;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Economy.UI;

/// <summary>
/// Shows a printed payment receipt. The receipt never changes after printing, so it is read once on opening.
/// </summary>
[UsedImplicitly]
public sealed partial class PaymentReceiptBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private PaymentReceiptWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PaymentReceiptWindow>();
        if (EntMan.TryGetComponent<PaymentReceiptComponent>(Owner, out var receipt))
            _window.SetReceipt(receipt);
    }
}
