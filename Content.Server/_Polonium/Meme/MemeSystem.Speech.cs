using Content.Shared._Polonium.Chat;
using Content.Shared._Polonium.Meme;
using Content.Shared.ActionBlocker;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Emoting;
using Content.Shared.Ghost.Components;
using Content.Shared.Pointing;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;

    /// <summary>
    /// Body whose words right now aren't its own.
    /// </summary>
    private EntityUid? _puppet;

    private void InitializeSpeech()
    {
        SubscribeLocalEvent<MemeComponent, SpeechRedirectEvent>(OnMemeSpeech);
        SubscribeLocalEvent<MemeCaptiveComponent, SpeechRedirectEvent>(OnCaptiveSpeech);
        SubscribeLocalEvent<MemeHostComponent, EntitySpokeEvent>(OnHostSpoke);

        SubscribeLocalEvent<MemeComponent, EmoteAttemptEvent>(OnMemeEmote);
        SubscribeLocalEvent<MemeCaptiveComponent, EmoteAttemptEvent>(OnCaptiveEmote);
        SubscribeLocalEvent<MemeCaptiveComponent, PointAttemptEvent>(OnCaptivePoint);
        SubscribeLocalEvent<MemeComponent, InGameOocMessageAttemptEvent>(OnMemeLooc);
        SubscribeLocalEvent<MemeCaptiveComponent, InGameOocMessageAttemptEvent>(OnCaptiveLooc);

        SubscribeLocalEvent<MemeComponent, MemeBorrowMouthActionEvent>(OnBorrowMouth);
    }

    private void OnMemeEmote(Entity<MemeComponent> ent, ref EmoteAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnCaptiveEmote(Entity<MemeCaptiveComponent> ent, ref EmoteAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnCaptivePoint(Entity<MemeCaptiveComponent> ent, ref PointAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnMemeLooc(Entity<MemeComponent> ent, ref InGameOocMessageAttemptEvent args)
    {
        args.Cancelled = true;
        Warn(ent, "meme-no-looc");
    }

    private void OnCaptiveLooc(Entity<MemeCaptiveComponent> ent, ref InGameOocMessageAttemptEvent args)
    {
        args.Cancelled = true;
        Warn(ent, "meme-no-looc");
    }

    #region The voice

    private void OnMemeSpeech(Entity<MemeComponent> ent, ref SpeechRedirectEvent args)
    {
        args.Handled = true;
        if (ent.Comp.Host is not { } host || args.Message.Length == 0)
            return;

        if (args.Type == InGameICChatType.Emote)
        {
            Warn(ent, "meme-no-emote");
            return;
        }

        if (IsMedicated(host))
        {
            Warn(ent, "meme-silenced");
            return;
        }

        if (!ent.Comp.BorrowMouth)
        {
            if (!CanHear(host))
            {
                Warn(ent, "meme-unreachable");
                return;
            }

            // A channel means nothing in a head.
            _chat.TryProcessRadioMessage(ent, args.Message, out var message, out _, true);
            if (message.Length == 0)
                return;

            SendVoice(ent, GetEar(host), message);
            Reveal(host);
            return;
        }

        if (!_actionBlocker.CanSpeak(host))
        {
            Warn(ent, "meme-mouth-mute");
            return;
        }

        ent.Comp.BorrowMouth = false;
        _adminLog.Add(LogType.Chat, LogImpact.Medium, $"{ToPrettyString(ent):meme} spoke as {ToPrettyString(host):host}: {args.Message}");
        SpeakAs(host, args.Message, args.Type);
        Tell(host, "meme-mouth-host");
    }

    private void OnBorrowMouth(Entity<MemeComponent> ent, ref MemeBorrowMouthActionEvent args)
    {
        if (args.Handled || ent.Comp.BorrowMouth || ent.Comp.Host is not { } host)
            return;

        if (!_actionBlocker.CanSpeak(host))
        {
            Warn(ent, "meme-mouth-mute");
            return;
        }

        ent.Comp.BorrowMouth = true;
        args.Handled = true;
        Tell(ent, "meme-mouth");
    }

    private void SpeakAs(EntityUid body, string message, InGameICChatType type, bool muttering = false)
    {
        _puppet = body;
        try
        {
            _chat.TrySendInGameICMessage(body,
                message,
                type,
                ChatTransmitRange.Normal,
                checkRadioPrefix: !muttering,
                ignoreActionBlocker: muttering);
        }
        finally
        {
            _puppet = null;
        }
    }

    private bool CanHear(EntityUid host)
    {
        return !IsMedicated(host) && !_awareness.IsOblivious(host);
    }

    #endregion

    #region Answers

    /// <summary>
    /// The host answers with an ordinary whisper, so there is time to find a quiet corner first.
    /// Something said louder passes for an answer only right after the voice.
    /// </summary>
    private void OnHostSpoke(Entity<MemeHostComponent> ent, ref EntitySpokeEvent args)
    {
        if (_puppet == ent.Owner || !TryGetMeme(ent, out var meme) || meme.Comp is { Controlling: true } or { Silenced: true })
            return;

        var whispered = args is { ObfuscatedMessage: not null, Channel: null };
        Answered(meme, ent, whispered ? meme.Comp.WhisperReplyTime : meme.Comp.AloudReplyTime);
    }

    private void OnCaptiveSpeech(Entity<MemeCaptiveComponent> ent, ref SpeechRedirectEvent args)
    {
        args.Handled = true;
        Warn(ent, "meme-captive-mute");
    }

    #endregion

    #region Messages

    private void SendVoice(Entity<MemeComponent> ent, EntityUid listener, string message)
    {
        if (TryComp<MemeHostComponent>(listener, out var host))
            host.LastVoice = _timing.CurTime;

        var text = FormattedMessage.EscapeText(message);
        var name = FormattedMessage.EscapeText(Name(listener));
        SendTo(listener, message, Loc.GetString("meme-voice", ("message", text)));
        SendTo(ent, message, Loc.GetString("meme-voice-own", ("name", name), ("message", text)));
        SendToGhosts(listener, message, Loc.GetString("meme-voice-ghosts", ("name", name), ("message", text)));
        PlayTo(listener, ent.Comp.VoiceSound);
        PlayTo(ent, ent.Comp.VoiceSound);
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(ent):meme} in the mind of {ToPrettyString(listener):host}: {message}");
    }

    /// <summary>
    /// Shows a line in the chat without a speaker, so no speech bubble gives it away.
    /// </summary>
    private void SendTo(EntityUid listener, string message, string wrapped)
    {
        if (TryComp<ActorComponent>(listener, out var actor))
            _chatManager.ChatMessageToOne(ChatChannel.Local, message, wrapped, default, false, actor.PlayerSession.Channel);
    }

    /// <summary>
    /// Ghosts who don't want to hear the whole station get only what happens next to them.
    /// </summary>
    private void SendToGhosts(EntityUid source, string message, string wrapped)
    {
        var ghosts = Filter.Empty().AddWhereAttachedEntity(uid => HasComp<GhostComponent>(uid)
            && (HasComp<GhostHearingComponent>(uid) || _transform.InRange(uid, source, SharedChatSystem.VoiceRange)));
        _chatManager.ChatMessageToManyFiltered(ghosts, ChatChannel.Local, message, wrapped, default, false, true, null);
    }

    #endregion
}
