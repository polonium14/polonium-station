using Content.Shared._Polonium.Research;
using Content.Shared.Research.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Research.UI;

[UsedImplicitly]
public sealed class ResearchTreeConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ResearchTreeConsoleMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<ResearchTreeConsoleMenu>();
        _menu.SetConsole(Owner);
        _menu.OnResearch += id => SendMessage(new ConsoleUnlockTechnologyMessage(id));
        _menu.OnServerSelection += () => SendMessage(new ConsoleServerSelectionMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ResearchTreeBoundInterfaceState treeState)
            _menu?.UpdateState(treeState);
    }
}
