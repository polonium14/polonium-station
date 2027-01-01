using System.Diagnostics.CodeAnalysis;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Radio.EntitySystems;
using Content.Shared._Polonium.Chat;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// A demon has no voice, people only hear crackling. It can talk through intercoms powered by its APC and straight into someone's mind.
/// </summary>
public sealed partial class PulseDemonSystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private RadioSystem _radio = default!;

    private void InitializeSpeech()
    {
        SubscribeLocalEvent<PulseDemonComponent, SpeechRedirectEvent>(OnSpeech);
    }

    private void OnSpeech(Entity<PulseDemonComponent> ent, ref SpeechRedirectEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (args.Type == InGameICChatType.Emote || args.Message.Length == 0 || !_mobState.IsAlive(ent))
            return;

        if (TryGetIntercom(ent, out var intercom))
        {
            _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(ent):player} speaks through {ToPrettyString(intercom.Value):intercom} as a pulse demon: {args.Message}");
            _chat.TrySendInGameICMessage(intercom.Value, args.Message, args.Type, ChatTransmitRange.Normal, checkRadioPrefix: false, ignoreActionBlocker: true);

            // A machine doesn't listen to its own speaker, so the radio gets the words directly.
            var microphone = intercom.Value.Comp;
            if (microphone.Enabled && _prototype.TryIndex(microphone.BroadcastChannel, out var channel))
                _radio.SendRadioMessage(intercom.Value, args.Message, channel, intercom.Value);
            return;
        }

        var coords = Transform(ent).Coordinates;
        _audio.PlayPvs(ent.Comp.VoiceSound, coords);
        _popup.PopupCoordinates(Loc.GetString("pulse-demon-crackle"), coords, PopupType.Small);
    }

    private bool TryGetIntercom(Entity<PulseDemonComponent> ent, [NotNullWhen(true)] out Entity<RadioMicrophoneComponent>? intercom)
    {
        intercom = null;
        var best = float.MaxValue;
        var from = _transform.GetWorldPosition(ent.Comp.Camera ?? ent.Owner);
        foreach (var machine in GetPoweredMachines(ent))
        {
            if (!HasComp<IntercomComponent>(machine)
                || !_receiverQuery.Comp(machine).Powered
                || !TryComp<RadioMicrophoneComponent>(machine, out var microphone))
                continue;

            var distance = (_transform.GetWorldPosition(machine) - from).LengthSquared();
            if (distance >= best)
                continue;

            best = distance;
            intercom = (machine, microphone);
        }

        return intercom != null;
    }

    private void Whisper(Entity<PulseDemonComponent> ent, EntityUid target, string message)
    {
        message = message.Trim();
        if (message.Length == 0
            || TerminatingOrDeleted(ent)
            || TerminatingOrDeleted(target)
            || !_mobState.IsAlive(ent)
            || !_transform.InRange(ent.Owner, target, SharedChatSystem.VoiceRange)
            || !TryComp<ActorComponent>(ent, out var actor)
            || _chatManager.HandleRateLimit(actor.PlayerSession) != RateLimitStatus.Allowed
            || _chatManager.MessageCharacterLimit(actor.PlayerSession, message))
            return;

        var text = FormattedMessage.EscapeText(message);
        var name = FormattedMessage.EscapeText(Name(target));
        _chat.SendLine(target, message, Loc.GetString("pulse-demon-whisper-heard", ("message", text)));
        _chat.SendLine(ent, message, Loc.GetString("pulse-demon-whisper-own", ("name", name), ("message", text)));
        _chat.SendLineToGhosts(ent, message, Loc.GetString("pulse-demon-whisper-ghosts", ("name", name), ("message", text)));
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(ent):player} whispered to {ToPrettyString(target):target} as a pulse demon: {message}");
    }
}
