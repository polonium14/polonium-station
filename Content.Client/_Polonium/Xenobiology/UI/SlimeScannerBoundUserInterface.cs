using Content.Shared._Polonium.Xenobiology;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Xenobiology.UI;

[UsedImplicitly]
public sealed class SlimeScannerBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private SlimeScannerWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<SlimeScannerWindow>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        switch (state)
        {
            case SlimeScannerSlimeState slime:
                _window?.ShowSlime(slime);
                break;
            case SlimeScannerExtractState extract:
                _window?.ShowExtract(extract);
                break;
        }
    }
}
