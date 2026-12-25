using Content.Client.Eui;
using Content.Shared._Polonium.Meme;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client._Polonium.Meme;

[UsedImplicitly]
public sealed class MemeOfferEui : BaseEui
{
    private readonly MemeOfferWindow _window = new();

    public MemeOfferEui()
    {
        _window.OnAnswer += accepted => SendMessage(new MemeOfferMessage(accepted));
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
    }

    public override void Opened()
    {
        base.Opened();
        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();
        _window.Close();
    }

    public override void HandleState(EuiStateBase state)
    {
        base.HandleState(state);

        if (state is MemeOfferEuiState cast)
            _window.UpdateState(cast);
    }
}
