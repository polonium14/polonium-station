using Content.Client.UserInterface.Fragments;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.CartridgeLoader.Cartridges;

public sealed partial class FinesUi : UIFragment
{
    private FinesUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new FinesUiFragment();
        _fragment.OnLookup += number => Send(new FinesLookupMessage(number), userInterface);
        _fragment.OnIssue += (number, amount, reason) => Send(new FinesIssueMessage(number, amount, reason), userInterface);
        _fragment.OnCancel += fine => Send(new FinesCancelMessage(fine), userInterface);
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is FinesUiState finesState)
            _fragment?.UpdateState(finesState);
    }

    private static void Send(CartridgeMessageEvent message, BoundUserInterface userInterface)
    {
        userInterface.SendMessage(new CartridgeUiMessage(message));
    }
}
