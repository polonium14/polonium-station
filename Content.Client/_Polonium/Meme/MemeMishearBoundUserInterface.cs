using System.Numerics;
using Content.Shared._Polonium.Meme;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Meme;

[UsedImplicitly]
public sealed class MemeMishearBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private static readonly Vector2 BesideActions = new(70, 110);

    private MemeMishearWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MemeMishearWindow>();
        // The player clicks on people around the host next, so the window can't open on top of them.
        if (!EntMan.System<UserInterfaceSystem>().TryGetPosition(Owner, UiKey, out _))
            LayoutContainer.SetPosition(_window, BesideActions);
        _window.SetDrafts(EntMan.System<MemeSystem>().Drafts);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is MemeMishearState cast)
            _window?.UpdateState(cast);
    }
}
