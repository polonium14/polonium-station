using Content.Client._Polonium.Replay.UI;
using Content.Client.Gameplay;
using Content.Client.UserInterface.Systems.Chat;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using static Robust.Client.UserInterface.Controls.LayoutContainer;

namespace Content.Client.Replay.UI;

/// <summary>
/// Gameplay state when observing/spectating an entity during a replay.
/// </summary>
[Virtual]
public partial class ReplaySpectateEntityState : GameplayState
{
    [Dependency] private ContentReplayPlaybackManager _replayManager = default!;

    protected override void Startup()
    {
        base.Startup();

        var screen = UserInterfaceManager.ActiveScreen;
        if (screen == null)
            return;

        screen.ShowWidget<GameTopMenuBar>(false);
        var replayWidget = screen.GetOrAddWidget<ReplayControlBar>(); // Polonium: own replay controls
        SetAnchorAndMarginPreset(replayWidget, LayoutPreset.TopLeft, margin: 10);
        replayWidget.Visible = !_replayManager.IsScreenshotMode;

        foreach (var chatbox in UserInterfaceManager.GetUIController<ChatUIController>().Chats)
        {
            chatbox.ChatInput.Visible = _replayManager.IsScreenshotMode;
        }
    }

    protected override void Shutdown()
    {
        var screen = UserInterfaceManager.ActiveScreen;
        if (screen != null)
        {
            screen.RemoveWidget<ReplayControlBar>(); // Polonium: own replay controls
            screen.ShowWidget<GameTopMenuBar>(true);
        }

        foreach (var chatbox in UserInterfaceManager.GetUIController<ChatUIController>().Chats)
        {
            chatbox.ChatInput.Visible = true;
        }

        base.Shutdown();
    }
}
