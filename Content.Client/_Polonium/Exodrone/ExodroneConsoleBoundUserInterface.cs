using Content.Shared._Polonium.Exodrone;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Exodrone;

[UsedImplicitly]
public sealed class ExodroneConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ExodroneConsoleWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ExodroneConsoleWindow>();
        _window.OnCommand += SendMessage;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ExodroneConsoleState cast)
            _window?.UpdateState(cast);
    }
}
