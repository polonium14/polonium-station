using Content.Client.Eui;
using Content.Client._Polonium.Xenobiology.UI;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Eui;
using JetBrains.Annotations;

namespace Content.Client._Polonium.Xenobiology;

[UsedImplicitly]
public sealed class SlimePotionConsentEui : BaseEui
{
    private readonly SlimePotionConsentWindow _window = new();

    public SlimePotionConsentEui()
    {
        _window.OnAnswer += accepted => SendMessage(new SlimePotionConsentMessage(accepted));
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
        if (state is SlimePotionConsentState cast)
            _window.SetQuestion(cast.Question);
    }
}
