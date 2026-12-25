using Content.Client.Research.UI;
using Content.Shared._Polonium.Research;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.Research.UI;

/// <summary>
/// Shows the research tree, or the usual technology cards while the server has the tree disabled.
/// </summary>
[UsedImplicitly]
public sealed class ResearchTreeConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private ResearchTreeConsoleMenu? _tree;

    [ViewVariables]
    private ResearchConsoleMenu? _cards;

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        // The window is opened only now, because the state tells which one the server wants.
        // If the setting changes, the server closes the old window, but the new state can come first.
        switch (state)
        {
            case ResearchTreeBoundInterfaceState tree when _cards == null:
                _tree ??= OpenTree();
                _tree.UpdateState(tree);
                break;
            case ResearchConsoleBoundInterfaceState cards when _tree == null:
                _cards ??= OpenCards();
                _cards.UpdatePanels(cards);
                _cards.UpdateInformationPanel(cards);
                break;
        }
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is ResearchTreePointsMessage points)
            _tree?.UpdatePoints(points.Points);
    }

    public override void OnProtoReload(PrototypesReloadedEventArgs args)
    {
        base.OnProtoReload(args);

        if (!args.WasModified<TechnologyPrototype>())
            return;

        _tree?.RefreshTechnologies();
        if (State is ResearchConsoleBoundInterfaceState cards)
            UpdateState(cards);
    }

    private ResearchTreeConsoleMenu OpenTree()
    {
        var menu = this.CreateWindow<ResearchTreeConsoleMenu>();
        menu.SetConsole(Owner);
        menu.OnResearch += Research;
        menu.OnServerSelection += SelectServer;
        return menu;
    }

    private ResearchConsoleMenu OpenCards()
    {
        var menu = this.CreateWindow<ResearchConsoleMenu>();
        menu.SetEntity(Owner);
        menu.OnTechnologyCardPressed += Research;
        menu.OnServerButtonPressed += SelectServer;
        return menu;
    }

    private void Research(string technology)
    {
        SendMessage(new ConsoleUnlockTechnologyMessage(technology));
    }

    private void SelectServer()
    {
        SendMessage(new ConsoleServerSelectionMessage());
    }
}
