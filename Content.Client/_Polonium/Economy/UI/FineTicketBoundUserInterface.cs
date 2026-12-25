using Content.Shared._Polonium.Economy;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Economy.UI;

/// <summary>
/// Shows a printed fine ticket. The ticket never changes after printing, so it is read once on opening.
/// </summary>
[UsedImplicitly]
public sealed partial class FineTicketBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private FineTicketWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<FineTicketWindow>();
        if (EntMan.TryGetComponent<FineTicketComponent>(Owner, out var ticket))
            _window.SetTicket(ticket);
    }
}
