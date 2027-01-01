using Content.Server.EUI;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Eui;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Asks a player whether they agree to what a potion would do to them.
/// </summary>
public sealed class SlimePotionConsentEui(string question, Action accepted) : BaseEui
{
    public override void Opened()
    {
        base.Opened();
        StateDirty();
    }

    public override EuiStateBase GetNewState()
    {
        return new SlimePotionConsentState(question);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (msg is not SlimePotionConsentMessage answer || IsShutDown)
            return;

        // Closed first, so that a second answer finds nothing to agree to.
        Close();
        if (answer.Accepted)
            accepted();
    }
}
