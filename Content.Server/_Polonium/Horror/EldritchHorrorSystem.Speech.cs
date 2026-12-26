using Content.Server.Chat.Systems;
using Content.Shared._Polonium.Chat;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Emoting;
using Content.Shared.Pointing;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Horror;

/// <summary>
/// The voice of a horror in a head, which only the host and ghosts hear. The host answers aloud, like to anyone else.
/// Horrors reach each other over a channel of their own, wherever they are.
/// </summary>
public sealed partial class EldritchHorrorSystem
{
    [Dependency] private ChatSystem _chat = default!;

    private static readonly ProtoId<RadioChannelPrototype> Brood = "HorrorBrood";

    private void InitializeSpeech()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, SpeechRedirectEvent>(OnSpeech);
        SubscribeLocalEvent<EldritchHorrorComponent, EmoteAttemptEvent>(OnEmote);
        SubscribeLocalEvent<EldritchHorrorComponent, PointAttemptEvent>(OnPoint);
        SubscribeLocalEvent<EldritchHorrorComponent, InGameOocMessageAttemptEvent>(OnLooc);
    }

    private void OnSpeech(Entity<EldritchHorrorComponent> ent, ref SpeechRedirectEvent args)
    {
        if (ent.Comp.Host is not { } host)
            return;

        var radio = _chat.TryProcessRadioMessage(ent, args.Message, out var message, out var channel, true);
        if (radio && channel?.ID == Brood.Id)
            return;

        args.Handled = true;
        if (args.Type != InGameICChatType.Emote && message.Length > 0)
            SendVoice(ent, host, message);
    }

    private void SendVoice(Entity<EldritchHorrorComponent> ent, EntityUid host, string message)
    {
        var text = FormattedMessage.EscapeText(message);
        _chat.SendLine(host, message, Loc.GetString("horror-voice", ("message", text)));
        _chat.SendLine(ent, message, Loc.GetString("horror-voice-own", ("message", text)));
        _chat.SendLineToGhosts(host, message, Loc.GetString("horror-voice-ghosts", ("name", FormattedMessage.EscapeText(Name(host))), ("message", text)));
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(ent):horror} in the head of {ToPrettyString(host):host}: {message}");
    }

    private void OnEmote(Entity<EldritchHorrorComponent> ent, ref EmoteAttemptEvent args)
    {
        if (ent.Comp.Host != null)
            args.Cancel();
    }

    private void OnPoint(Entity<EldritchHorrorComponent> ent, ref PointAttemptEvent args)
    {
        if (ent.Comp.Host != null)
            args.Cancel();
    }

    private void OnLooc(Entity<EldritchHorrorComponent> ent, ref InGameOocMessageAttemptEvent args)
    {
        if (ent.Comp.Host == null)
            return;

        args.Cancelled = true;
        Warn(ent, "mind-takeover-no-looc");
    }

    private void AddBroodChannel(EntityUid host)
    {
        EnsureComp<ActiveRadioComponent>(host).Channels.Add(Brood);
        EnsureComp<IntrinsicRadioReceiverComponent>(host);
        if (!EnsureComp<IntrinsicRadioTransmitterComponent>(host, out var transmitter))
            transmitter.Channels.Clear();

        transmitter.Channels.Add(Brood);
    }

    private void RemoveBroodChannel(EntityUid host)
    {
        if (TryComp<ActiveRadioComponent>(host, out var active) && active.Channels.Remove(Brood) && active.Channels.Count == 0)
        {
            RemComp(host, active);
            RemComp<IntrinsicRadioReceiverComponent>(host);
        }

        if (TryComp<IntrinsicRadioTransmitterComponent>(host, out var transmitter) && transmitter.Channels.Remove(Brood) && transmitter.Channels.Count == 0)
            RemComp(host, transmitter);
    }
}
