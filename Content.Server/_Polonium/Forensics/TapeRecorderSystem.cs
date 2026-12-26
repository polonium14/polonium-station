using System.Text;
using Content.Server.Chat.Systems;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Chat;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Events;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Forensics;

public sealed partial class TapeRecorderSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private const string TimeFormat = @"mm\:ss";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TapeRecorderComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<TapeRecorderComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<TapeRecorderComponent, EntInsertedIntoContainerMessage>(OnTapeInserted);
        SubscribeLocalEvent<TapeRecorderComponent, EntRemovedFromContainerMessage>(OnTapeRemoved);
        SubscribeLocalEvent<TapeRecorderComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<TapeRecorderComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<TapeRecorderComponent, ListenEvent>(OnListen);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TapeRecorderComponent>();
        while (query.MoveNext(out var uid, out var recorder))
        {
            if (recorder.Mode is not (TapeRecorderMode.Recording or TapeRecorderMode.Playing) || GetTape((uid, recorder)) is not { } tape)
                continue;

            var position = _timing.CurTime - recorder.TapeStart;
            if (recorder.Mode == TapeRecorderMode.Recording)
            {
                if (position >= tape.Capacity)
                    SetMode((uid, recorder), TapeRecorderMode.Idle);
                continue;
            }

            if (recorder.NextLine >= tape.Lines.Count)
            {
                SetMode((uid, recorder), TapeRecorderMode.Idle);
                continue;
            }

            var line = tape.Lines[recorder.NextLine];
            if (line.Time > position)
                continue;

            recorder.NextLine++;
            _chat.TrySendInGameICMessage(uid,
                Loc.GetString("tape-recorder-playback", ("speaker", line.Speaker), ("text", line.Text)),
                InGameICChatType.Speak,
                ChatTransmitRange.GhostRangeLimit,
                checkRadioPrefix: false,
                ignoreActionBlocker: true); // A recorder has no speech of its own.
        }
    }

    private void OnInit(Entity<TapeRecorderComponent> ent, ref ComponentInit args)
    {
        _slots.AddItemSlot(ent.Owner, TapeRecorderComponent.TapeSlotId, ent.Comp.TapeSlot);
        UpdateMode(ent);
    }

    private void OnRemove(Entity<TapeRecorderComponent> ent, ref ComponentRemove args)
    {
        _slots.RemoveItemSlot(ent.Owner, ent.Comp.TapeSlot);
    }

    private void OnTapeInserted(Entity<TapeRecorderComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == TapeRecorderComponent.TapeSlotId)
            SetMode(ent, TapeRecorderMode.Idle);
    }

    private void OnTapeRemoved(Entity<TapeRecorderComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != TapeRecorderComponent.TapeSlotId || TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.Mode == TapeRecorderMode.Recording && TryComp<CassetteTapeComponent>(args.Entity, out var tape))
            FinishRecording(ent, tape);

        ent.Comp.Mode = TapeRecorderMode.Empty;
        UpdateMode(ent);
    }

    private CassetteTapeComponent? GetTape(Entity<TapeRecorderComponent> ent)
    {
        return CompOrNull<CassetteTapeComponent>(ent.Comp.TapeSlot.Item);
    }

    private void SetMode(Entity<TapeRecorderComponent> ent, TapeRecorderMode mode)
    {
        var tape = GetTape(ent);
        if (ent.Comp.Mode == TapeRecorderMode.Recording && tape != null)
            FinishRecording(ent, tape);

        ent.Comp.Mode = tape == null ? TapeRecorderMode.Empty : mode;
        switch (ent.Comp.Mode)
        {
            // A new recording goes after what is already on the tape.
            case TapeRecorderMode.Recording:
                ent.Comp.TapeStart = _timing.CurTime - tape!.Used;
                break;
            case TapeRecorderMode.Playing:
                ent.Comp.TapeStart = _timing.CurTime;
                ent.Comp.NextLine = 0;
                break;
        }

        UpdateMode(ent);
    }

    private void FinishRecording(Entity<TapeRecorderComponent> ent, CassetteTapeComponent tape)
    {
        var used = _timing.CurTime - ent.Comp.TapeStart;
        tape.Used = used < tape.Capacity ? used : tape.Capacity;
    }

    private void UpdateMode(Entity<TapeRecorderComponent> ent)
    {
        if (ent.Comp.Mode == TapeRecorderMode.Recording)
            EnsureComp<ActiveListenerComponent>(ent).Range = ent.Comp.Range;
        else
            RemCompDeferred<ActiveListenerComponent>(ent);

        _appearance.SetData(ent, TapeRecorderVisuals.Mode, ent.Comp.Mode);
    }

    private void OnListen(Entity<TapeRecorderComponent> ent, ref ListenEvent args)
    {
        if (ent.Comp.Mode != TapeRecorderMode.Recording
            || args.Source == ent.Owner
            || GetTape(ent) is not { } tape
            || tape.Lines.Count >= tape.MaxLines)
            return;

        tape.Lines.Add(new TapeLine(_timing.CurTime - ent.Comp.TapeStart, Identity.Name(args.Source, EntityManager), args.Message));
    }

    private void OnUseInHand(Entity<TapeRecorderComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        Switch(ent, ent.Comp.Mode is TapeRecorderMode.Idle or TapeRecorderMode.Empty ? TapeRecorderMode.Recording : TapeRecorderMode.Idle, args.User);
    }

    private void OnGetVerbs(Entity<TapeRecorderComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || ent.Comp.Mode == TapeRecorderMode.Empty)
            return;

        var user = args.User;
        if (ent.Comp.Mode != TapeRecorderMode.Idle)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("tape-recorder-verb-stop"),
                Act = () => Switch(ent, TapeRecorderMode.Idle, user),
            });
            return;
        }

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("tape-recorder-verb-record"),
            Priority = 2,
            Act = () => Switch(ent, TapeRecorderMode.Recording, user),
        });
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("tape-recorder-verb-play"),
            Priority = 1,
            Act = () => Switch(ent, TapeRecorderMode.Playing, user),
        });
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("tape-recorder-verb-print"),
            Act = () => Print(ent, user),
        });
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("tape-recorder-verb-wipe"),
            Priority = -1,
            Act = () => Wipe(ent, user),
        });
    }

    private void Switch(Entity<TapeRecorderComponent> ent, TapeRecorderMode mode, EntityUid user)
    {
        if (GetTape(ent) is not { } tape)
        {
            _popup.PopupEntity(Loc.GetString("tape-recorder-no-tape"), ent, user);
            return;
        }

        if (mode == TapeRecorderMode.Recording && (tape.Used >= tape.Capacity || tape.Lines.Count >= tape.MaxLines))
        {
            _popup.PopupEntity(Loc.GetString("tape-recorder-full"), ent, user);
            return;
        }

        if (mode == TapeRecorderMode.Playing && tape.Lines.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("tape-recorder-blank"), ent, user);
            return;
        }

        SetMode(ent, mode);
        LocId message = mode switch
        {
            TapeRecorderMode.Recording => "tape-recorder-recording",
            TapeRecorderMode.Playing => "tape-recorder-playing",
            _ => "tape-recorder-stopped",
        };
        _popup.PopupEntity(Loc.GetString(message), ent);
    }

    private void Wipe(Entity<TapeRecorderComponent> ent, EntityUid user)
    {
        if (ent.Comp.Mode != TapeRecorderMode.Idle || GetTape(ent) is not { } tape)
            return;

        tape.Lines.Clear();
        tape.Used = TimeSpan.Zero;
        _popup.PopupEntity(Loc.GetString("tape-recorder-wiped"), ent, user);
    }

    private void Print(Entity<TapeRecorderComponent> ent, EntityUid user)
    {
        if (GetTape(ent) is not { Lines.Count: > 0 } tape)
        {
            _popup.PopupEntity(Loc.GetString("tape-recorder-blank"), ent, user);
            return;
        }

        if (ent.Comp.NextPrint > _timing.CurTime)
        {
            _popup.PopupEntity(Loc.GetString("tape-recorder-print-cooldown"), ent, user);
            return;
        }

        ent.Comp.NextPrint = _timing.CurTime + ent.Comp.PrintCooldown;

        var text = new StringBuilder();
        foreach (var line in tape.Lines)
        {
            text.AppendLine(Loc.GetString("tape-recorder-transcript-line",
                ("time", line.Time.ToString(TimeFormat)),
                ("speaker", FormattedMessage.EscapeText(line.Speaker)),
                ("text", FormattedMessage.EscapeText(line.Text))));
        }

        var paper = Spawn(ent.Comp.Transcript, Transform(user).Coordinates);
        _paper.SetContent(paper, text.ToString());
        _hands.PickupOrDrop(user, paper);
        _audio.PlayPvs(ent.Comp.PrintSound, ent);
    }
}
