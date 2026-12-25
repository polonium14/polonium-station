using Content.Client._Polonium.Chat;
using Content.Shared._Polonium.Meme;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Meme;

[UsedImplicitly]
public sealed partial class MemeHeldBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IUserInterfaceManager _ui = default!;

    private MemeHeldBubble? _bubble;
    private EntityUid _speaker;

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not MemeHeldState cast)
            return;

        if (!EntMan.TryGetEntity(cast.Speaker, out var speaker))
            return;

        if (_bubble == null || _speaker != speaker)
        {
            Clear();
            _speaker = speaker.Value;
            EntMan.System<TypingMaskSystem>().Mark(_speaker, MemeSystem.Turquoise);
            _bubble = new MemeHeldBubble(_speaker, EntMan.System<MemeSystem>().Drafts);
            _bubble.OnEdit += line => SendMessage(new MemeEditLineMessage(line));
            _bubble.OnChange += (line, text, prepared) => SendMessage(new MemeChangeLineMessage(line, text, prepared));
            _ui.WindowRoot.AddChild(_bubble);
        }

        _bubble.UpdateState(cast);
    }

    private void Clear()
    {
        if (_bubble == null)
            return;

        EntMan.System<TypingMaskSystem>().Mark(_speaker, null);
        _bubble.Orphan();
        _bubble = null;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
            Clear();
    }
}
