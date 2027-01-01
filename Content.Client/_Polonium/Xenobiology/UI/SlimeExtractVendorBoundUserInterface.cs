using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Access.Systems;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Xenobiology.UI;

[UsedImplicitly]
public sealed partial class SlimeExtractVendorBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPlayerManager _player = default!;

    [ViewVariables]
    private SlimeExtractVendorWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<SlimeExtractVendorWindow>();

        // The server checks the access again, this only hides buttons that would not work.
        _window.CanManage = _player.LocalEntity is { } player && EntMan.System<AccessReaderSystem>().IsAllowed(player, Owner);
        _window.OnBuy += (extract, price) => SendMessage(new SlimeExtractVendorBuyMessage(extract, price));
        _window.OnTake += extract => SendMessage(new SlimeExtractVendorTakeMessage(extract));
        _window.OnSetPrice += (extract, price) => SendMessage(new SlimeExtractVendorSetPriceMessage(extract, price));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);
        if (state is SlimeExtractVendorState vendor)
            _window?.Update(vendor);
    }
}
