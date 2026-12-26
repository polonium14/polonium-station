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
        _fragment.OnLogin += pin => Send(new NanoBankLoginMessage(pin), userInterface);
        _fragment.OnLookup += number => Send(new NanoBankLookupMessage(number), userInterface);
        _fragment.OnTransfer += (number, amount) => Send(new NanoBankTransferMessage(number, amount), userInterface);
        _fragment.OnOrder += (product, reason) => Send(new NanoBankOrderMessage(product, reason), userInterface);
        _fragment.OnPayFine += fine => Send(new NanoBankPayFineMessage(fine), userInterface);
        _fragment.OnContractPost += (title, description, reward) => Send(new NanoBankContractPostMessage(title, description, reward), userInterface);
        _fragment.OnContractAction += (contract, revision, action) => Send(new NanoBankContractActionMessage(contract, revision, action), userInterface);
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
