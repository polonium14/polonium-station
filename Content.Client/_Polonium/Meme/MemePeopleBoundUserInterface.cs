using Content.Shared._Polonium.Meme;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Meme;

[UsedImplicitly]
public sealed class MemePeopleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MemePeopleWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MemePeopleWindow>();
        _window.OnJump += person => SendMessage(new MemeJumpMessage(person));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is MemePeopleState cast)
            _window?.UpdateState(cast);
    }
}
