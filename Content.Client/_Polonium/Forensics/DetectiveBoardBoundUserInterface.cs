using Content.Shared._Polonium.Forensics;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Forensics;

[UsedImplicitly]
public sealed class DetectiveBoardBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private DetectiveBoardWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<DetectiveBoardWindow>();
        _window.OnMessage += SendMessage;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is DetectiveBoardState board)
            _window?.UpdateBoard(board);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        if (message is DetectiveBoardContentMessage content)
            _window?.UpdateContent(content);
    }
}
