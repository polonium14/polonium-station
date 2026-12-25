using Content.Server.EUI;
using Content.Shared._Polonium.Meme;
using Content.Shared.Eui;

namespace Content.Server._Polonium.Meme;

public sealed class MemeOfferEui(MemeSystem system, EntityUid person, MemeOfferEuiState state) : BaseEui
{
    private bool _answered;

    public override void Opened()
    {
        base.Opened();
        StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        return state;
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is MemeOfferMessage answer)
            Answer(answer.Accepted);
    }

    public override void Closed()
    {
        base.Closed();
        Answer(false);
    }

    private void Answer(bool accepted)
    {
        if (_answered)
            return;

        _answered = true;
        system.AnswerOffer(person, accepted);
        if (!IsShutDown)
            Close();
    }
}
