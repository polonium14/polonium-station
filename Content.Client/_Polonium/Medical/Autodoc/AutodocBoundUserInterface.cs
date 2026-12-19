using Content.Shared._Polonium.Medical.Autodoc;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Medical.Autodoc;

[UsedImplicitly]
public sealed class AutodocBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private AutodocWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<AutodocWindow>();
        _window.OnStart += () => SendMessage(new AutodocStartMessage());
        _window.OnStop += () => SendMessage(new AutodocStopMessage());
        _window.OnUnlock += pin => SendMessage(new AutodocUnlockMessage(pin));
        _window.OnEject += () => SendMessage(new AutodocEjectMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is AutodocBuiState autodoc)
            _window?.UpdateState(autodoc);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is AutodocViewerMessage viewer)
            _window?.UpdateViewer(viewer);
    }
}
