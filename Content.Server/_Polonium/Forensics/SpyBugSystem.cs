using Content.Server.Administration;
using Content.Server.Chat.Managers;
using Content.Shared._Polonium.Forensics;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Chat;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Speech;
using Content.Shared.Speech.Components;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Hidden microphones and cameras, and the receivers that pick them up on a private frequency.
/// </summary>
public sealed partial class SpyBugSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private EyeSystem _eye = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRoleSystem _roles = default!;

    private const int MinFrequency = 1200;
    private const int MaxFrequency = 1600;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpyBugComponent, MapInitEvent>(OnBugInit);
        SubscribeLocalEvent<SpyBugComponent, ListenEvent>(OnListen);
        SubscribeLocalEvent<SpyBugComponent, ExaminedEvent>(OnBugExamined);
        SubscribeLocalEvent<SpyBugComponent, GetVerbsEvent<Verb>>(OnBugVerbs);
        SubscribeLocalEvent<SpyBugComponent, EntityTerminatingEvent>(OnBugTerminating);

        SubscribeLocalEvent<SpyReceiverComponent, ExaminedEvent>(OnReceiverExamined);
        // Before the click reaches the bug, its storage would swallow the receiver.
        SubscribeLocalEvent<SpyReceiverComponent, BeforeRangedInteractEvent>(OnReceiverInteract);
        SubscribeLocalEvent<SpyReceiverComponent, GetVerbsEvent<Verb>>(OnReceiverVerbs);
        SubscribeLocalEvent<SpyReceiverComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<SpyReceiverComponent, ToggleSpyBugViewEvent>(OnToggleView);
        SubscribeLocalEvent<SpyReceiverComponent, GotUnequippedEvent>(OnUnequipped);
    }

    private void OnBugInit(Entity<SpyBugComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Frequency == 0)
            ent.Comp.Frequency = _random.Next(MinFrequency, MaxFrequency + 1);

        EnsureComp<ActiveListenerComponent>(ent).Range = ent.Comp.Range;
    }

    private void OnListen(Entity<SpyBugComponent> ent, ref ListenEvent args)
    {
        var message = Loc.GetString("spy-bug-message",
            ("frequency", ent.Comp.Frequency),
            ("speaker", FormattedMessage.EscapeText(Identity.Name(args.Source, EntityManager))),
            ("message", FormattedMessage.EscapeText(args.Message)));

        var receivers = EntityQueryEnumerator<SpyReceiverComponent, TransformComponent>();
        while (receivers.MoveNext(out var uid, out var receiver, out var xform))
        {
            var listener = xform.ParentUid;
            if (receiver.Frequency != ent.Comp.Frequency
                || listener == args.Source
                || !TryComp<ActorComponent>(listener, out var actor)
                || !IsInUse(uid, listener))
                continue;

            _chat.ChatMessageToOne(ChatChannel.Radio, args.Message, message, ent, false, actor.PlayerSession.Channel);
        }
    }

    private bool IsInUse(EntityUid receiver, EntityUid user)
    {
        return _hands.IsHolding(user, receiver) || _inventory.TryGetContainingSlot(receiver, out _);
    }

    private bool KnowsAboutBug(Entity<SpyBugComponent> bug, EntityUid user)
    {
        return !bug.Comp.Disguised
               || _minds.TryGetMind(user, out var mind, out _) && _roles.MindIsAntagonist(mind)
               || HasTunedReceiver(user, bug.Comp.Frequency);
    }

    /// <summary>
    /// Whoever listens to a bug knows it is one.
    /// </summary>
    private bool HasTunedReceiver(EntityUid user, int frequency)
    {
        var receivers = EntityQueryEnumerator<SpyReceiverComponent, TransformComponent>();
        while (receivers.MoveNext(out var uid, out var receiver, out var xform))
        {
            if (receiver.Frequency == frequency && xform.ParentUid == user && IsInUse(uid, user))
                return true;
        }

        return false;
    }

    private void OnBugExamined(Entity<SpyBugComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange && KnowsAboutBug(ent, args.Examiner))
            args.PushMarkup(Loc.GetString("spy-bug-examine", ("frequency", ent.Comp.Frequency)));
    }

    private void OnReceiverExamined(Entity<SpyReceiverComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("spy-receiver-examine", ("frequency", ent.Comp.Frequency)));
    }

    private void OnBugVerbs(Entity<SpyBugComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.CanAccess && args.CanInteract && args.Hands != null && KnowsAboutBug(ent, args.User))
            AddFrequencyVerb(ent, args, frequency => ent.Comp.Frequency = frequency);
    }

    private void OnReceiverVerbs(Entity<SpyReceiverComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (args.CanAccess && args.CanInteract && args.Hands != null)
            AddFrequencyVerb(ent, args, frequency => ent.Comp.Frequency = frequency);
    }

    private void AddFrequencyVerb(EntityUid device, GetVerbsEvent<Verb> args, Action<int> setFrequency)
    {
        var user = args.User;
        if (!TryComp<ActorComponent>(user, out var actor))
            return;

        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("spy-bug-frequency-verb"),
            Act = () => _dialog.OpenDialog<int>(actor.PlayerSession,
                Loc.GetString("spy-bug-frequency-title"),
                Loc.GetString("spy-bug-frequency-prompt", ("min", MinFrequency), ("max", MaxFrequency)),
                frequency =>
                {
                    // The dialog may stay open long after the device changed hands.
                    if (Deleted(device) || Deleted(user))
                        return;

                    if (!_blocker.CanInteract(user, device) || !_interaction.InRangeAndAccessible(user, device))
                    {
                        _popup.PopupEntity(Loc.GetString("spy-bug-frequency-out-of-reach"), user, user);
                        return;
                    }

                    setFrequency(Math.Clamp(frequency, MinFrequency, MaxFrequency));
                    _popup.PopupEntity(Loc.GetString("spy-bug-frequency-set"), device, user);
                }),
        });
    }

    private void OnReceiverInteract(Entity<SpyReceiverComponent> ent, ref BeforeRangedInteractEvent args)
    {
        // Once tuned, the receiver can be put away into the bug as usual.
        if (args.Handled
            || !args.CanReach
            || !TryComp<SpyBugComponent>(args.Target, out var bug)
            || bug.Frequency == ent.Comp.Frequency)
            return;

        args.Handled = true;
        ent.Comp.Frequency = bug.Frequency;
        _popup.PopupEntity(Loc.GetString("spy-receiver-tuned", ("frequency", bug.Frequency)), ent, args.User);
    }

    private void OnGetActions(Entity<SpyReceiverComponent> ent, ref GetItemActionsEvent args)
    {
        if (!args.InHands && ent.Comp.ViewAction is { } action)
            args.AddAction(ref ent.Comp.ViewActionEntity, action);
    }

    private void OnToggleView(Entity<SpyReceiverComponent> ent, ref ToggleSpyBugViewEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (HasComp<SpyBugViewerComponent>(args.Performer))
        {
            StopWatching(args.Performer);
            return;
        }

        if (FindCamera(ent.Comp.Frequency) is not { } camera)
        {
            _popup.PopupEntity(Loc.GetString("spy-receiver-no-signal"), args.Performer, args.Performer);
            return;
        }

        var viewer = AddComp<SpyBugViewerComponent>(args.Performer);
        viewer.Bug = camera;
        viewer.Receiver = ent;
        _eye.SetTarget(args.Performer, GetOutermost(camera));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // The bug changes hands and pockets, and the eye has to follow whatever it is in.
        var query = EntityQueryEnumerator<SpyBugViewerComponent, EyeComponent>();
        while (query.MoveNext(out var uid, out var viewer, out var eye))
        {
            if (!TryComp<SpyBugComponent>(viewer.Bug, out var bug)
                || CompOrNull<SpyReceiverComponent>(viewer.Receiver)?.Frequency != bug.Frequency)
            {
                StopWatching(uid);
                continue;
            }

            var target = GetOutermost(viewer.Bug);
            if (eye.Target != target)
                _eye.SetTarget(uid, target, eye);
        }
    }

    private EntityUid GetOutermost(EntityUid bug)
    {
        return _container.TryGetOuterContainer(bug, Transform(bug), out var container) ? container.Owner : bug;
    }

    private EntityUid? FindCamera(int frequency)
    {
        var bugs = EntityQueryEnumerator<SpyBugComponent>();
        while (bugs.MoveNext(out var uid, out var bug))
        {
            if (bug.Camera && bug.Frequency == frequency)
                return uid;
        }

        return null;
    }

    private void OnUnequipped(Entity<SpyReceiverComponent> ent, ref GotUnequippedEvent args)
    {
        if (CompOrNull<SpyBugViewerComponent>(args.EquipTarget)?.Receiver == ent.Owner)
            StopWatching(args.EquipTarget);
    }

    private void OnBugTerminating(Entity<SpyBugComponent> ent, ref EntityTerminatingEvent args)
    {
        var query = EntityQueryEnumerator<SpyBugViewerComponent>();
        while (query.MoveNext(out var uid, out var viewer))
        {
            if (viewer.Bug == ent.Owner)
                StopWatching(uid);
        }
    }

    private void StopWatching(EntityUid viewer)
    {
        RemCompDeferred<SpyBugViewerComponent>(viewer);
        if (!TerminatingOrDeleted(viewer))
            _eye.SetTarget(viewer, null);
    }
}

/// <summary>
/// Someone looking through the camera of a spy bug.
/// </summary>
[RegisterComponent]
[Access(typeof(SpyBugSystem))]
public sealed partial class SpyBugViewerComponent : Component
{
    public EntityUid Bug;
    public EntityUid Receiver;
}
