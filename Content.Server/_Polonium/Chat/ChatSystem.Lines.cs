using Content.Shared.Chat;
using Content.Shared.Ghost.Components;
using Robust.Shared.Player;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// Shows someone a line without a speaker, so that no speech bubble gives it away. For voices only they can hear.
    /// </summary>
    public void SendLine(EntityUid listener, string message, string wrapped)
    {
        if (TryComp<ActorComponent>(listener, out var actor))
            _chatManager.ChatMessageToOne(ChatChannel.Local, message, wrapped, default, false, actor.PlayerSession.Channel);
    }

    /// <summary>
    /// The same for ghosts. Those who don't want to hear the whole station get only what happens next to them.
    /// </summary>
    public void SendLineToGhosts(EntityUid source, string message, string wrapped)
    {
        var ghosts = Filter.Empty().AddWhereAttachedEntity(uid => HasComp<GhostComponent>(uid)
            && (_ghostHearingQuery.HasComp(uid) || _transform.InRange(uid, source, VoiceRange)));
        _chatManager.ChatMessageToManyFiltered(ghosts, ChatChannel.Local, message, wrapped, default, false, true, null);
    }
}
