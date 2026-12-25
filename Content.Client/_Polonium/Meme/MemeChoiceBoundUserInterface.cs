using Content.Shared._Polonium.Meme;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Meme;

[UsedImplicitly]
public sealed class MemeChoiceBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MemeChoiceWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MemeChoiceWindow>();
        _window.OnChoose += head => SendMessage(new MemeChooseMessage(head));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is MemeChoiceState cast)
            _window?.UpdateState(cast);
    }
}
