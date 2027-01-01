using Content.Shared._Polonium.Exodrone;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Exodrone;

[UsedImplicitly]
public sealed class ExoscannerConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ExoscannerConsoleWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ExoscannerConsoleWindow>();
        _window.OnCommand += SendMessage;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ExoscannerConsoleState cast)
            _window?.UpdateState(cast);
    }
}
