using Content.Shared._Polonium.Restaurant;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Restaurant.UI;

[UsedImplicitly]
public sealed partial class RestaurantTerminalBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private RestaurantTerminalWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<RestaurantTerminalWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.OnSetOpen += open => SendMessage(new RestaurantTerminalSetOpenMessage(open));
        _window.OnArrangeSeats += () => SendMessage(new RestaurantTerminalArrangeSeatsMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is RestaurantTerminalUiState terminalState)
            _window?.UpdateState(terminalState);
    }
}
