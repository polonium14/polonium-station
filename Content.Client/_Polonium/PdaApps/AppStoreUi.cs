using Content.Client.UserInterface.Fragments;
using Content.Shared._Polonium.PdaApps;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.PdaApps;

public sealed partial class AppStoreUi : UIFragment
{
    private AppStoreUiFragment? _fragment;

    public override Control GetUIFragmentRoot()
    {
        return _fragment!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _fragment = new AppStoreUiFragment();
        _fragment.OnDownload += app => userInterface.SendMessage(new CartridgeUiMessage(new AppStoreDownloadMessage(app)));
        _fragment.OnCancel += () => userInterface.SendMessage(new CartridgeUiMessage(new AppStoreCancelMessage()));
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is AppStoreUiState storeState)
            _fragment?.UpdateState(storeState);
    }
}
