namespace Content.Client.UserInterface.Systems.Chat;

public sealed partial class ChatUIController
{
    private bool _killFeed;

    /// <summary>
    /// Whether the chat filters offer the kill feed.
    /// </summary>
    public void SetKillFeed(bool offered)
    {
        if (_killFeed == offered)
            return;

        _killFeed = offered;
        UpdateChannelPermissions();
    }
}
