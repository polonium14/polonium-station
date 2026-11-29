using Content.Client.UserInterface.Fragments;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.CartridgeLoader.Cartridges;

public sealed partial class NanoBankUi : UIFragment
{
    private NanoBankUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new NanoBankUiFragment();
        _fragment.OnLookup += number => Send(new NanoBankLookupMessage(number), userInterface);
        _fragment.OnTransfer += (number, amount, pin) => Send(new NanoBankTransferMessage(number, amount, pin), userInterface);
        _fragment.OnWithdraw += (amount, pin) => Send(new NanoBankWithdrawMessage(amount, pin), userInterface);
        _fragment.OnLink += (number, pin) => Send(new NanoBankLinkMessage(number, pin), userInterface);
        _fragment.OnOrder += (product, reason, pin) => Send(new NanoBankOrderMessage(product, reason, pin), userInterface);
        _fragment.OnPayFine += (fine, pin) => Send(new NanoBankPayFineMessage(fine, pin), userInterface);
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is NanoBankUiState bankState)
            _fragment?.UpdateState(bankState);
    }

    private static void Send(CartridgeMessageEvent message, BoundUserInterface userInterface)
    {
        userInterface.SendMessage(new CartridgeUiMessage(message));
    }
}
