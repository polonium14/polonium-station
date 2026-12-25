using System.Numerics;
using Content.Shared._Polonium.Meme;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Meme;

[UsedImplicitly]
public sealed partial class MemePhrasesBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private static readonly Vector2 BesideActions = new(70, 110);

    [Dependency] private IOverlayManager _overlay = default!;

    private readonly MemeListenersOverlay _listeners = new();
    private MemePhrasesWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<MemePhrasesWindow>();
        // The player clicks on people around the host next, so the window can't open on top of them.
        if (!EntMan.System<UserInterfaceSystem>().TryGetPosition(Owner, UiKey, out _))
            LayoutContainer.SetPosition(_window, BesideActions);
        _window.OnPin += memory => SendMessage(new MemePinMessage(memory));
        _window.OnPick += (memory, speaker) => SendMessage(new MemePickMessage(memory, speaker));
        _window.OnCancel += () => SendMessage(new MemeCancelOrderMessage());
        _overlay.AddOverlay(_listeners);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not MemePhrasesState cast)
            return;

        _listeners.State = cast;
        _window?.UpdateState(cast);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            _overlay.RemoveOverlay(_listeners);
    }
}
