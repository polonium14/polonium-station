using Content.Shared._Polonium.Research;
using Content.Shared.Research.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Research.UI;

[UsedImplicitly]
public sealed class ResearchExperimentConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ResearchExperimentConsoleMenu? _menu;

    protected override void Open()
    {
        base.Open();
        _menu = this.CreateWindow<ResearchExperimentConsoleMenu>();
        _menu.ServerButton.OnPressed += _ => SendMessage(new ConsoleServerSelectionMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ResearchExperimentBoundInterfaceState experimentState)
            _menu?.UpdateState(experimentState);
    }
}
