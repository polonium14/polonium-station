using System.Linq;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Meme;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Mind.Components;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private ExamineSystemShared _examine = default!;

    private static readonly char[] SentenceEnd = ['.', '!', '?', '…'];

    private void InitializePhrases()
    {
        SubscribeLocalEvent<MemeComponent, ListenerHearsMessageEvent>(OnMemeHears, before: [typeof(Body.HearingSystem)]);
        SubscribeLocalEvent<ActorComponent, ListenerHearsMessageEvent>(OnListenerHears, before: [typeof(Body.HearingSystem)]);

        SubscribeLocalEvent<MemeComponent, MemePinMessage>(OnPin);
        SubscribeLocalEvent<MemeComponent, MemePickMessage>(OnPick);
        SubscribeLocalEvent<MemeComponent, MemeCancelOrderMessage>(OnCancelOrder);
    }

    private static bool IsClear(in ListenerHearsMessageEvent args)
    {
        return args.Channel == ChatChannel.Local
               || args.Channel == ChatChannel.Whisper && args.Distance <= SharedChatSystem.WhisperClearRange;
    }

    private bool HasMind(EntityUid uid)
    {
        return CompOrNull<MindContainerComponent>(uid)?.HasMind == true;
    }

    #region Memory

    private void OnMemeHears(Entity<MemeComponent> ent, ref ListenerHearsMessageEvent args)
    {
        if (ent.Comp.Host == null
            || args.Source == _puppet
            || !IsClear(args)
            || !HasMind(args.Source))
            return;

        Remember(ent, Identity.Name(args.Source, EntityManager), args.Message);

        if (!TryComp<MemeMishearingComponent>(ent, out var mishearing) || !Catches((ent, ent, mishearing), args))
            return;

        args.Held = true;
        _chat.SendLine(ent, args.Message, args.WrappedMessage);
    }

    public void Remember(Entity<MemeComponent> ent, string speaker, string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        if (words < ent.Comp.MinWords || ent.Comp.Archive.Any(known => known.Text == text))
            return;

        ent.Comp.Archive.Add(new MemeMemory(ent.Comp.NextMemoryId++, speaker, text, _ticker.RoundDuration()));
        if (ent.Comp.Archive.Count(known => !known.Pinned) > ent.Comp.ArchiveLimit)
            ent.Comp.Archive.Remove(ent.Comp.Archive.First(known => !known.Pinned));

        UpdateUis(ent);
    }

    private void OnPin(Entity<MemeComponent> ent, ref MemePinMessage args)
    {
        if (args.Actor == ent.Owner)
            TogglePin(ent, args.Memory);
    }

    public void TogglePin(Entity<MemeComponent> ent, int id)
    {
        var index = ent.Comp.Archive.FindIndex(known => known.Id == id);
        if (index < 0)
            return;

        var memory = ent.Comp.Archive[index];
        if (!memory.Pinned && ent.Comp.Archive.Count(known => known.Pinned) >= ent.Comp.PinLimit)
        {
            Warn(ent, "meme-pin-limit", ("limit", ent.Comp.PinLimit));
            return;
        }

        ent.Comp.Archive[index] = memory with { Pinned = !memory.Pinned };
        UpdateUis(ent);
    }

    #endregion

    #region Foreign phrases

    private MemePhrasesState GetPhrasesState(Entity<MemeComponent> ent)
    {
        return new MemePhrasesState([..ent.Comp.Archive],
            GetNeighbours(ent),
            ent.Comp.PickedMemory,
            ent.Comp.PickedSpeaker is { } speaker && !TerminatingOrDeleted(speaker) ? GetNetEntity(speaker) : null,
            ent.Comp.PickedSpeaker is { } picked && !TerminatingOrDeleted(picked) ? Identity.Name(picked, EntityManager) : string.Empty,
            GetWaiting(ent),
            ent.Comp.PhrasesToOpen,
            ent.Comp.MinWords,
            ent.Comp.Attention,
            ent.Comp.PhraseCost,
            ent.Comp.NextPhrase);
    }

    private MemeWaiting? GetWaiting(Entity<MemeComponent> ent)
    {
        if (ent.Comp.Order is not { } order
            || TerminatingOrDeleted(order.Listener)
            || order.Speaker is { } other && TerminatingOrDeleted(other))
            return null;

        return new MemeWaiting(GetNetEntity(order.Listener),
            Identity.Name(order.Listener, EntityManager),
            order.Speaker is { } speaker ? Identity.Name(speaker, EntityManager) : null);
    }

    private List<MemeNeighbour> GetNeighbours(Entity<MemeComponent> ent)
    {
        var neighbours = new List<MemeNeighbour>();
        if (ent.Comp.Host is not { } host)
            return neighbours;

        neighbours.Add(new MemeNeighbour(GetNetEntity(host), Identity.Name(host, EntityManager), true, null));
        var query = EntityQueryEnumerator<ActorComponent, MindContainerComponent, TransformComponent>();
        var place = Transform(host).Coordinates;
        while (query.MoveNext(out var uid, out _, out _, out var xform))
        {
            if (uid == host
                || !place.TryDistance(EntityManager, _transform, xform.Coordinates, out var distance)
                || distance > ent.Comp.PhraseRange
                || !CanSee(host, uid)
                || _mobState.IsIncapacitated(uid)
                || !_examine.InRangeUnOccluded(host, uid, ent.Comp.PhraseRange))
                continue;

            // Someone with a trace needs no phrases, so they show as open.
            int? heard = CanReturn(ent, uid) ? ent.Comp.PhrasesToOpen
                : CanHearPhrases(ent, uid) ? GetHeard(ent, uid)
                : null;
            neighbours.Add(new MemeNeighbour(GetNetEntity(uid), Identity.Name(uid, EntityManager), false, heard));
        }

        return neighbours;
    }

    /// <summary>
    /// Ghosts and other anomalies are near too, but their presence is nobody's business.
    /// </summary>
    private bool CanSee(EntityUid host, EntityUid uid)
    {
        var layers = MetaData(uid).VisibilityMask;
        return TryComp<EyeComponent>(host, out var eye) && (eye.VisibilityMask & layers) == layers;
    }

    private int GetHeard(Entity<MemeComponent> ent, EntityUid uid)
    {
        return CompOrNull<MemeListenerComponent>(uid) is { } listener && listener.Meme == ent.Owner ? listener.Heard : 0;
    }

    private bool IsOpen(Entity<MemeComponent> ent, EntityUid uid)
    {
        return GetHeard(ent, uid) >= ent.Comp.PhrasesToOpen;
    }

    private bool CanReturn(Entity<MemeComponent> ent, EntityUid uid)
    {
        return GetDepth(ent, uid) != MemeDepth.None && CanEnter(ent, uid, out _);
    }

    private bool CanHearPhrases(Entity<MemeComponent> ent, EntityUid uid)
    {
        return CanEnter(ent, uid, out _) && !_awareness.IsOblivious(uid) && !_hearing.IsDeaf(uid);
    }

    private void OnPick(Entity<MemeComponent> ent, ref MemePickMessage args)
    {
        if (args.Actor == ent.Owner)
            Pick(ent, args.Memory, GetEntity(args.Speaker));
    }

    /// <summary>
    /// Sets what the next click on a person will be about.
    /// </summary>
    public void Pick(Entity<MemeComponent> ent, int? memory, EntityUid? speaker = null)
    {
        ent.Comp.PickedMemory = memory;
        ent.Comp.PickedSpeaker = speaker;
        UpdateUis(ent);
    }

    private void PickListener(Entity<MemeComponent> ent, EntityUid listener)
    {
        if (ent.Comp.PickedMemory is not { } memory || ent.Comp.Archive.All(known => known.Id != memory))
        {
            _popup.PopupEntity(Loc.GetString("meme-phrase-pick-first"), listener, ent, PopupType.SmallCaution);
            _ui.TryOpenUi(ent.Owner, MemeUiKey.Phrases, ent);
            return;
        }

        if (!TryOrder(ent, memory, listener, ent.Comp.PickedSpeaker, out var reason))
            _popup.PopupEntity(Loc.GetString(reason, ("target", NameOf(listener))), listener, ent, PopupType.SmallCaution);
        else if (ent.Comp.PickedSpeaker is { } speaker)
            _popup.PopupEntity(Loc.GetString("meme-phrase-ordered-from", ("speaker", NameOf(speaker))), listener, ent, PopupType.Medium);
        else
            _popup.PopupEntity(Loc.GetString("meme-phrase-ordered"), listener, ent, PopupType.Medium);
    }

    /// <summary>
    /// Has the listener hear a memory at the end of whatever the speaker says next. Without a speaker it can be anyone.
    /// </summary>
    public bool TryOrder(Entity<MemeComponent> ent, int memory, EntityUid listener, EntityUid? speaker, out LocId reason)
    {
        reason = default;
        if (ent.Comp.Host is not { } host
            || ent.Comp.Controlling
            || speaker is { } other && TerminatingOrDeleted(other)
            || ent.Comp.Archive.All(known => known.Id != memory))
            reason = "meme-phrase-failed";
        else if (listener == speaker)
            reason = "meme-phrase-own-words";
        else if (IsMedicated(host))
            reason = "meme-silenced";
        else if (listener != host && CanReturn(ent, listener))
            reason = "meme-phrase-traced";
        else if (_timing.CurTime < ent.Comp.NextPhrase)
            reason = "meme-phrase-too-soon";
        else if (ent.Comp.Attention < ent.Comp.PhraseCost)
            reason = "meme-phrase-no-attention";
        else if (listener != host && !CanEnter(ent, listener, out var closed))
            reason = closed;
        else if (!CanHearPhrases(ent, listener))
            reason = "meme-phrase-deaf";
        else if (!SeeEachOther(ent, host, speaker, listener))
            reason = "meme-phrase-apart";
        else
        {
            ent.Comp.Order = new MemeOrder(memory, listener, speaker, _timing.CurTime + ent.Comp.OrderTime);
            UpdateUis(ent);
            return true;
        }

        return false;
    }

    private bool SeeEachOther(Entity<MemeComponent> ent, EntityUid host, EntityUid? speaker, EntityUid listener)
    {
        var range = ent.Comp.PhraseRange;
        return _examine.InRangeUnOccluded(host, listener, range)
               && (speaker is not { } other
                   || (other == host || _examine.InRangeUnOccluded(host, other, range))
                   && _examine.InRangeUnOccluded(other, listener, range * 2));
    }

    private bool WaitsFor(MemeOrder order, EntityUid source)
    {
        return order.Speaker is { } speaker ? speaker == source : source != order.Listener && HasMind(source);
    }

    private void OnCancelOrder(Entity<MemeComponent> ent, ref MemeCancelOrderMessage args)
    {
        if (args.Actor != ent.Owner)
            return;

        ent.Comp.Order = null;
        UpdateUis(ent);
    }

    private void UpdateOrder(Entity<MemeComponent> ent, TimeSpan now)
    {
        if (ent.Comp.Order is not { } order || now < order.End)
            return;

        ent.Comp.Order = null;
        Tell(ent, "meme-phrase-expired");
    }

    private void OnListenerHears(Entity<ActorComponent> ent, ref ListenerHearsMessageEvent args)
    {
        if (args.Late || TryHold(ent, ref args))
            return;

        // Next to a clean copy from the radio the phrase would give itself away.
        if (!IsClear(args) || args.AlsoRadio || args.Source == _puppet)
            return;

        var query = EntityQueryEnumerator<MemeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Order is not { } order || order.Listener != ent.Owner || !WaitsFor(order, args.Source))
                continue;

            Entity<MemeComponent> meme = (uid, comp);
            if (comp.Host is not { } host
                || comp.Archive.Find(known => known.Id == order.Memory) is not { } memory
                || comp.Attention < comp.PhraseCost
                || IsMedicated(host)
                || !CanHearPhrases(meme, ent)
                || !SeeEachOther(meme, host, args.Source, ent))
                continue;

            args.Replace(Append(args.Message, memory.Text));
            comp.Order = null;
            comp.Archive.Remove(memory);
            comp.NextPhrase = _timing.CurTime + comp.PhraseInterval;
            AddAttention(meme, -comp.PhraseCost);
            Heard(meme, ent, args.Source, memory);
            return;
        }
    }

    private static string Append(string line, string phrase)
    {
        line = line.TrimEnd();
        if (line.Length > 0 && !SentenceEnd.Contains(line[^1]))
            line += '.';

        return $"{line} {char.ToUpper(phrase[0])}{phrase[1..]}";
    }

    private void Heard(Entity<MemeComponent> ent, EntityUid uid, EntityUid speaker, MemeMemory memory)
    {
        var listener = EnsureComp<MemeListenerComponent>(uid);
        if (listener.Meme != ent.Owner)
            listener.Heard = 0;

        listener.Meme = ent;
        listener.Heard++;
        listener.ForgetAt = _timing.CurTime + ent.Comp.ForgetTime;
        _chat.SendLineToGhosts(uid, memory.Text, HeardLine(uid, speaker, memory.Text));
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(uid):target} heard {ToPrettyString(speaker):speaker} also say, because of {ToPrettyString(ent):meme}: {memory.Text}");

        if (listener.Heard >= ent.Comp.PhrasesToOpen)
            Tell(ent, "meme-listener-open", ("target", NameOf(uid)));
        else
            Tell(ent, "meme-phrase-heard", ("target", NameOf(uid)), ("heard", listener.Heard), ("phrases", ent.Comp.PhrasesToOpen));

        UpdateUis(ent);
    }

    private void UpdateListeners(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MemeListenerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var listener, out var xform))
        {
            if (!TryComp<MemeComponent>(listener.Meme, out var meme))
            {
                RemCompDeferred<MemeListenerComponent>(uid);
                continue;
            }

            if (meme.Host is { } host
                && Transform(host).Coordinates.TryDistance(EntityManager, _transform, xform.Coordinates, out var distance)
                && distance <= meme.PhraseRange)
                listener.ForgetAt = now + meme.ForgetTime;
            else if (now >= listener.ForgetAt)
                RemCompDeferred<MemeListenerComponent>(uid);
        }
    }

    #endregion
}
