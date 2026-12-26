using System.Linq;
using Content.Server._Polonium.Chat;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Chat;
using Content.Shared._Polonium.Meme;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.IdentityManagement;
using Content.Shared.Players.RateLimiting;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Speech.EntitySystems;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private ShutUpSystem _shutUp = default!;
    [Dependency] private SpeechSoundSystem _voice = default!;

    private void InitializeMishearing()
    {
        SubscribeLocalEvent<SpeechComponent, BeforeSpeechSoundEvent>(OnBeforeSpeechSound);
        SubscribeLocalEvent<MemeMishearingComponent, ComponentShutdown>(OnMishearingShutdown);

        SubscribeLocalEvent<MemeComponent, MemeMishearActionEvent>(OnMishear);
        SubscribeLocalEvent<MemeComponent, MemeEditLineMessage>(OnEditLine);
        SubscribeLocalEvent<MemeComponent, MemeChangeLineMessage>(OnChangeLine);
    }

    #region Beginning and end

    private void OnMishear(Entity<MemeComponent> ent, ref MemeMishearActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.MishearAction = args.Action;
        _ui.TryToggleUi(ent.Owner, MemeUiKey.Mishear, ent.Owner);
    }

    private bool CanMishear(EntityUid host)
    {
        return CanHear(host) && !_hearing.IsDeaf(host);
    }

    /// <summary>
    /// Begins to stop whatever the speaker says to the host.
    /// </summary>
    public bool TryMishear(Entity<MemeComponent> ent, EntityUid speaker)
    {
        if (ent.Comp.Host is not { } host || ent.Comp.Controlling)
            return false;

        LocId reason;
        if (HasComp<MemeMishearingComponent>(ent))
            reason = "meme-mishear-active";
        else if (IsMedicated(host))
            reason = "meme-silenced";
        else if (_timing.CurTime < ent.Comp.NextMishear)
            reason = "meme-mishear-too-soon";
        else if (speaker == host)
            reason = "meme-mishear-own-words";
        else if (!HasMind(speaker))
            reason = "meme-target-mindless";
        else if (!CanMishear(host))
            reason = "meme-mishear-deaf";
        else if (!SeeEachOther(ent, host, speaker, host))
            reason = "meme-phrase-apart";
        else if (ent.Comp.Attention < ent.Comp.MishearCost)
            reason = "meme-mishear-no-attention";
        else
        {
            var mishearing = EnsureComp<MemeMishearingComponent>(ent);
            mishearing.Speaker = speaker;
            mishearing.Victim = host;
            mishearing.End = _timing.CurTime + ent.Comp.MishearTime;

            _ui.CloseUi(ent.Owner, MemeUiKey.Mishear);
            _actions.SetCooldown(ent.Comp.MishearAction, ent.Comp.MishearTime);
            UpdateHeldUi((ent, ent, mishearing));
            _popup.PopupEntity(Loc.GetString("meme-mishear-start", ("victim", NameOf(host))), speaker, ent, PopupType.Medium);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):meme} can change what {ToPrettyString(host):target} hears from {ToPrettyString(speaker):speaker}");
            return true;
        }

        _popup.PopupEntity(Loc.GetString(reason, ("target", NameOf(host))), speaker, ent, PopupType.SmallCaution);
        return false;
    }

    private void OnMishearingShutdown(Entity<MemeMishearingComponent> ent, ref ComponentShutdown args)
    {
        DeliverAll(ent);
        if (TerminatingOrDeleted(ent) || !TryComp<MemeComponent>(ent, out var meme))
            return;

        meme.NextMishear = _timing.CurTime + meme.MishearInterval;
        // Texts for the next time can be written during the pause.
        _actions.ClearCooldown(meme.MishearAction);
        _ui.CloseUi(ent.Owner, MemeUiKey.Held);
        Tell(ent, "meme-mishear-end");
    }

    private void UpdateMishearing(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MemeMishearingComponent, MemeComponent>();
        while (query.MoveNext(out var uid, out var mishearing, out var meme))
        {
            Entity<MemeComponent> ent = (uid, meme);
            if (TerminatingOrDeleted(mishearing.Speaker) || TerminatingOrDeleted(mishearing.Victim))
            {
                RemCompDeferred<MemeMishearingComponent>(uid);
                continue;
            }

            if (meme.Host != mishearing.Victim || meme.Controlling || !CanMishear(mishearing.Victim))
            {
                mishearing.End = now;
                Hurry(mishearing, now);
            }
            else if (mishearing.Held.Count > 0
                     && (_mobState.IsIncapacitated(mishearing.Speaker)
                         || !_transform.InRange(mishearing.Speaker, mishearing.Victim, SharedChatSystem.VoiceRange)))
                Hurry(mishearing, now);

            if (mishearing.Held.Count > 0
                && now >= mishearing.NextLine
                && (mishearing.Held[0].Changed || now >= mishearing.Held[0].Deadline))
            {
                mishearing.NextLine = now + meme.LineInterval;
                Deliver((uid, mishearing));
            }

            if (mishearing.Held.Count == 0 && (now >= mishearing.End || mishearing.Changes >= meme.MishearLimit))
                RemCompDeferred<MemeMishearingComponent>(uid);
        }
    }

    #endregion

    #region Lines on their way

    private bool Catches(Entity<MemeComponent, MemeMishearingComponent> ent, in ListenerHearsMessageEvent args)
    {
        var mishearing = ent.Comp2;
        if (args.Source != mishearing.Speaker
            || args.Source == _puppet
            || args.AlsoRadio
            || ent.Comp1.Host != mishearing.Victim
            || mishearing.Held.Count == 0 && _timing.CurTime >= mishearing.End)
            return false;

        var clear = args.Channel == ChatChannel.Local
                    || args.Channel == ChatChannel.Whisper
                    && _transform.InRange(args.Source, mishearing.Victim, SharedChatSystem.WhisperClearRange);

        return clear
               && CanMishear(mishearing.Victim)
               && SeeEachOther((ent, ent.Comp1), mishearing.Victim, args.Source, mishearing.Victim);
    }

    private bool TryHold(EntityUid listener, ref ListenerHearsMessageEvent args)
    {
        var query = EntityQueryEnumerator<MemeMishearingComponent, MemeComponent>();
        while (query.MoveNext(out var uid, out var mishearing, out var meme))
        {
            if (mishearing.Victim != listener || mishearing.Speaker != args.Source)
                continue;

            if (!Catches((uid, meme, mishearing), args))
            {
                // Nothing may overtake the words said before.
                if (args.Channel is ChatChannel.Local or ChatChannel.Whisper)
                    DeliverAll((uid, mishearing));

                continue;
            }

            var now = _timing.CurTime;
            args.Held = true;
            mishearing.Held.Add(new MemeHeldWords
            {
                Id = mishearing.NextId++,
                Channel = args.Channel,
                Distance = args.Distance,
                Real = args.Message,
                Text = args.Message,
                Wrapped = args.WrappedMessage,
                Deadline = now >= mishearing.End ? now : now + meme.HoldTime,
            });

            if (mishearing.Held.Count == 1)
                MaskTyping(mishearing, true);

            UpdateHeldUi((uid, meme, mishearing));
            return true;
        }

        return false;
    }

    /// <summary>
    /// The voice would tell the victim that the speaker is done typing.
    /// </summary>
    private void OnBeforeSpeechSound(Entity<SpeechComponent> ent, ref BeforeSpeechSoundEvent args)
    {
        var query = EntityQueryEnumerator<MemeMishearingComponent>();
        while (query.MoveNext(out var mishearing))
        {
            if (mishearing.Speaker != ent.Owner || mishearing.Held.LastOrDefault() is not { } words || words.Real != args.Message)
                continue;

            words.Voiced = true;
            args.Excluded = mishearing.Victim;
        }
    }

    private void MaskTyping(MemeMishearingComponent mishearing, bool typing)
    {
        if (!TerminatingOrDeleted(mishearing.Speaker) && TryComp<ActorComponent>(mishearing.Victim, out var actor))
            RaiseNetworkEvent(new TypingMaskEvent(GetNetEntity(mishearing.Speaker), typing), actor.PlayerSession);
    }

    private static void Hurry(MemeMishearingComponent mishearing, TimeSpan now)
    {
        foreach (var words in mishearing.Held)
        {
            if (words.Deadline > now)
                words.Deadline = now;
        }
    }

    private void DeliverAll(Entity<MemeMishearingComponent> ent)
    {
        while (ent.Comp.Held.Count > 0)
        {
            Deliver(ent);
        }
    }

    private void Deliver(Entity<MemeMishearingComponent> ent)
    {
        var words = ent.Comp.Held[0];
        ent.Comp.Held.RemoveAt(0);
        if (ent.Comp.Held.Count == 0)
            MaskTyping(ent, false);

        var speaker = TerminatingOrDeleted(ent.Comp.Speaker) ? default : ent.Comp.Speaker;
        var victim = ent.Comp.Victim;
        if (TryComp<ActorComponent>(victim, out var actor))
        {
            var heard = new ListenerHearsMessageEvent(speaker, words.Channel, words.Distance, words.Text, words.Wrapped) { Late = true };
            RaiseLocalEvent(victim, ref heard);
            _chatManager.ChatMessageToOne(heard.Channel, heard.Message, heard.WrappedMessage, speaker, false, actor.PlayerSession.Channel);
            if (words.Voiced && TryComp<SpeechComponent>(speaker, out var speech))
                _audio.PlayEntity(_voice.GetSpeechSound((speaker, speech), words.Text), victim, speaker);
        }

        if (!TryComp<MemeComponent>(ent, out var meme))
            return;

        if (words.Changed && !TerminatingOrDeleted(victim))
            Misheard((ent, meme), speaker, victim, words);

        UpdateHeldUi((ent, meme, ent));
    }

    private void Misheard(Entity<MemeComponent> ent, EntityUid speaker, EntityUid victim, MemeHeldWords words)
    {
        var line = HeardLine(victim, speaker, words.Text);
        _chat.SendLine(ent, words.Text, line);
        _chat.SendLineToGhosts(victim, words.Text, line);
        _adminLog.Add(LogType.Chat, LogImpact.Medium, $"{ToPrettyString(victim):target} misheard {ToPrettyString(speaker):speaker} because of {ToPrettyString(ent):meme}, said: {words.Real}, heard: {words.Text}");
    }

    private string HeardLine(EntityUid victim, EntityUid speaker, string message)
    {
        return Loc.GetString("meme-mishear-heard",
            ("victim", FormattedMessage.EscapeText(Name(victim))),
            ("speaker", FormattedMessage.EscapeText(speaker.IsValid() ? Identity.Name(speaker, EntityManager) : Loc.GetString("meme-mishear-someone"))),
            ("message", FormattedMessage.EscapeText(message)));
    }

    #endregion

    #region Changing them

    private bool TryGetLine(Entity<MemeComponent> ent, int id, out Entity<MemeMishearingComponent> mishearing, out MemeHeldWords words)
    {
        mishearing = default;
        words = default!;
        if (!TryComp<MemeMishearingComponent>(ent, out var comp) || comp.Held.Find(held => held.Id == id) is not { Changed: false } held)
            return false;

        mishearing = (ent, comp);
        words = held;
        return true;
    }

    private void OnEditLine(Entity<MemeComponent> ent, ref MemeEditLineMessage args)
    {
        if (args.Actor == ent.Owner)
            TryEdit(ent, args.Line);
    }

    /// <summary>
    /// Gives the anomaly more time for a line, once.
    /// </summary>
    public bool TryEdit(Entity<MemeComponent> ent, int id)
    {
        if (!TryGetLine(ent, id, out var mishearing, out var words) || words.Editing)
            return false;

        words.Editing = true;
        words.Deadline = _timing.CurTime + ent.Comp.EditTime;
        UpdateHeldUi((ent, ent, mishearing));
        return true;
    }

    private void OnChangeLine(Entity<MemeComponent> ent, ref MemeChangeLineMessage args)
    {
        if (args.Actor != ent.Owner
            || args.Prepared && args.Text.Length > DraftLength
            || !TryComp<ActorComponent>(ent, out var actor)
            || _chatManager.HandleRateLimit(actor.PlayerSession) != RateLimitStatus.Allowed
            || _chatManager.MessageCharacterLimit(actor.PlayerSession, args.Text)
            || _shutUp.TryHandle(actor.PlayerSession, args.Text))
            return;

        TryChange(ent, args.Line, args.Text, args.Prepared);
    }

    private float GetMishearCost(Entity<MemeComponent> ent, MemeMishearingComponent mishearing)
    {
        return mishearing.Changes == 0 ? ent.Comp.MishearCost : ent.Comp.NextMishearCost;
    }

    /// <summary>
    /// Puts other words in place of the ones the victim hasn't heard yet.
    /// </summary>
    public bool TryChange(Entity<MemeComponent> ent, int id, string text, bool prepared)
    {
        if (!TryGetLine(ent, id, out var mishearing, out var words))
            return false;

        if (prepared)
            text = InTheirWords(mishearing.Comp.Speaker, words.Real, text);

        text = _chat.TidySpeech(text);
        if (text.Length == 0)
            return false;

        var now = _timing.CurTime;
        if (text == words.Real)
        {
            words.Deadline = now;
            return true;
        }

        var cost = GetMishearCost(ent, mishearing);
        if (!HasAttention(ent, cost))
            return false;

        AddAttention(ent, -cost);
        mishearing.Comp.Changes++;
        words.Changed = true;
        words.Text = text;
        words.Wrapped = Rewrap(mishearing.Comp.Speaker, words, text);

        var last = mishearing.Comp.Changes >= ent.Comp.MishearLimit;
        foreach (var next in mishearing.Comp.Held)
        {
            if (next.Changed)
                continue;

            if (last)
                next.Deadline = now;
            else if (next.Deadline < now + ent.Comp.HoldTime)
                next.Deadline = now + ent.Comp.HoldTime;
        }

        UpdateUis(ent);
        UpdateHeldUi((ent, ent, mishearing));
        return true;
    }

    /// <summary>
    /// A text written beforehand gets the speaker's accent. If it begins with an ellipsis, it goes on after the real words.
    /// </summary>
    private string InTheirWords(EntityUid speaker, string real, string text)
    {
        text = text.Trim();
        var goesOn = text.StartsWith("...") || text.StartsWith('…');
        if (goesOn)
            text = text.TrimStart('.', '…', ' ');

        if (text.Length == 0)
            return text;

        text = _chat.TransformSpeech(speaker, text);
        return goesOn && text.Length > 0 ? Append(real, text) : text;
    }

    private string Rewrap(EntityUid speaker, MemeHeldWords words, string text)
    {
        // Out loud people say, ask and shout, and that depends on the words.
        if (words.Channel == ChatChannel.Local)
            return _chat.WrapSpeech(speaker, text);

        var whisper = new ListenerHearsMessageEvent(speaker, words.Channel, words.Distance, words.Real, words.Wrapped);
        whisper.Replace(text);
        return whisper.WrappedMessage;
    }

    #endregion

    #region Windows

    private MemeMishearState GetMishearState(Entity<MemeComponent> ent)
    {
        return new MemeMishearState(ent.Comp.Attention,
            ent.Comp.MishearCost,
            ent.Comp.NextMishearCost,
            ent.Comp.MishearLimit,
            HasComp<MemeMishearingComponent>(ent),
            ent.Comp.NextMishear);
    }

    private void UpdateHeldUi(Entity<MemeComponent, MemeMishearingComponent> ent)
    {
        if (ent.Comp2.LifeStage > ComponentLifeStage.Running || TerminatingOrDeleted(ent.Comp2.Speaker) || TerminatingOrDeleted(ent.Comp2.Victim))
            return;

        var name = new TransformSpeakerNameEvent(ent.Comp2.Speaker, Name(ent.Comp2.Speaker));
        RaiseLocalEvent(ent.Comp2.Speaker, name);

        _ui.TryOpenUi(ent.Owner, MemeUiKey.Held, ent.Owner);
        _ui.SetUiState(ent.Owner,
            MemeUiKey.Held,
            new MemeHeldState(GetNetEntity(ent.Comp2.Speaker),
                name.VoiceName,
                ent.Comp2.Held.Select(words => new MemeHeldLine(words.Id, words.Text, words.Deadline, words.Editing, words.Changed)).ToList(),
                ent.Comp1.Attention,
                GetMishearCost((ent, ent.Comp1), ent.Comp2)));
    }

    #endregion
}
