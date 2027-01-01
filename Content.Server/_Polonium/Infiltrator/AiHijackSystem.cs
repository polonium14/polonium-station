using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Popups;
using Content.Server.Silicons.Laws;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Lets a station AI be taken over with a device plugged into its core.
/// The crew can stop it by unplugging the device, and undo it later by uploading new laws.
/// </summary>
public sealed partial class AiHijackSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedStationAiSystem _stationAi = default!;
    [Dependency] private SiliconLawSystem _laws = default!;

    private const string DeviceContainer = "ai_hijack_device";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AiHijackDeviceComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<AiHijackDeviceComponent, AiHijackAttachDoAfterEvent>(OnAttached);
        SubscribeLocalEvent<AiHijackInProgressComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<AiHijackInProgressComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<AiHijackInProgressComponent, AiHijackDetachDoAfterEvent>(OnDetached);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<AiHijackInProgressComponent>();
        while (query.MoveNext(out var uid, out var hijack))
        {
            if (!TryComp<AiHijackDeviceComponent>(hijack.Device, out var device))
            {
                RemCompDeferred<AiHijackInProgressComponent>(uid);
                continue;
            }

            // The AI was carded or died, there is nothing to take over.
            if (!_stationAi.TryGetHeld(new Entity<StationAiCoreComponent?>(uid, null), out var held) || held != hijack.Ai || _mobState.IsDead(hijack.Ai))
            {
                Detach((uid, hijack));
                continue;
            }

            if (_timing.CurTime >= hijack.FinishAt)
            {
                Finish((uid, hijack), device);
                continue;
            }

            if (_timing.CurTime < hijack.NextWarning)
                continue;

            hijack.NextWarning = _timing.CurTime + device.WarningInterval;
            _audio.PlayPvs(device.WarningSound, uid);
            TellAi(hijack.Ai, "ai-hijack-warning");
        }
    }

    private void OnAfterInteract(Entity<AiHijackDeviceComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } core || !HasComp<StationAiCoreComponent>(core))
            return;

        args.Handled = true;
        if (HasComp<AiHijackInProgressComponent>(core))
        {
            _popup.PopupEntity(Loc.GetString("ai-hijack-already"), core, args.User);
            return;
        }

        if (!_stationAi.TryGetHeld(new Entity<StationAiCoreComponent?>(core, null), out var held) || _mobState.IsDead(held.Value))
        {
            _popup.PopupEntity(Loc.GetString("ai-hijack-no-ai"), core, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.AttachDelay, new AiHijackAttachDoAfterEvent(), ent, core, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };
        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("ai-hijack-attaching", ("user", args.User), ("core", core)), core, PopupType.MediumCaution);
    }

    private void OnAttached(Entity<AiHijackDeviceComponent> ent, ref AiHijackAttachDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } core || HasComp<AiHijackInProgressComponent>(core))
            return;

        if (!_stationAi.TryGetHeld(new Entity<StationAiCoreComponent?>(core, null), out var held) || _mobState.IsDead(held.Value))
            return;

        if (!_container.Insert(ent.Owner, _container.EnsureContainer<ContainerSlot>(core, DeviceContainer)))
            return;

        args.Handled = true;
        var hijack = AddComp<AiHijackInProgressComponent>(core);
        hijack.Device = ent;
        hijack.Ai = held.Value;
        hijack.User = args.User;
        hijack.FinishAt = _timing.CurTime + ent.Comp.HijackTime;
        hijack.NextWarning = _timing.CurTime + ent.Comp.WarningInterval;

        _audio.PlayPvs(ent.Comp.WarningSound, core);
        _popup.PopupEntity(Loc.GetString("ai-hijack-attached"), core, args.User);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):player} started taking over {ToPrettyString(held.Value):target}");
    }

    private void OnExamined(Entity<AiHijackInProgressComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("ai-hijack-examine"));
    }

    private void OnGetVerbs(Entity<AiHijackInProgressComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.CanComplexInteract || args.Hands == null || args.User == ent.Comp.Ai)
            return;

        var user = args.User;
        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("ai-hijack-verb-detach"),
            Act = () => StartDetach(ent, user),
            Priority = 2,
        });
    }

    private void StartDetach(Entity<AiHijackInProgressComponent> ent, EntityUid user)
    {
        if (!TryComp<AiHijackDeviceComponent>(ent.Comp.Device, out var device))
            return;

        var doAfter = new DoAfterArgs(EntityManager, user, device.DetachDelay, new AiHijackDetachDoAfterEvent(), ent, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };
        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("ai-hijack-detaching", ("user", user), ("core", ent.Owner)), ent, PopupType.Medium);
    }

    private void OnDetached(Entity<AiHijackInProgressComponent> ent, ref AiHijackDetachDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} stopped the takeover of {ToPrettyString(ent.Comp.Ai):target}");
        Detach(ent);
    }

    private void Detach(Entity<AiHijackInProgressComponent> ent)
    {
        if (Exists(ent.Comp.Ai))
            TellAi(ent.Comp.Ai, "ai-hijack-detached");

        _container.TryRemoveFromContainer(ent.Comp.Device, true);
        RemComp<AiHijackInProgressComponent>(ent);
    }

    private void Finish(Entity<AiHijackInProgressComponent> ent, AiHijackDeviceComponent device)
    {
        var ai = ent.Comp.Ai;
        var laws = _laws.GetLaws(ai).Clone();
        laws.Laws.Insert(0, new SiliconLaw
        {
            LawString = Loc.GetString(device.Law),
            Order = 0,
            LawIdentifierOverride = Loc.GetString("ion-storm-law-scrambled-number", ("length", 5)),
        });

        // Does everything a foreign law needs: marks the AI as subverted for the admins and tells the player.
        var lawsEv = new IonStormLawsEvent(laws);
        RaiseLocalEvent(ai, ref lawsEv);

        EnsureComp<IntrinsicRadioTransmitterComponent>(ai).Channels.Add(device.Channel);
        EnsureComp<ActiveRadioComponent>(ai).Channels.Add(device.Channel);
        _audio.PlayPvs(device.LawSound, ent);

        _adminLog.Add(LogType.SiliconLaw, LogImpact.Extreme, $"{ToPrettyString(ent.Comp.User):player} took over {ToPrettyString(ai):target} for the Syndicate");
        _chat.SendAdminAlert(Loc.GetString("ai-hijack-admin-alert", ("ai", ToPrettyString(ai)), ("user", ToPrettyString(ent.Comp.User))));

        var ev = new AiHijackedEvent(ai, ent.Comp.Device);
        RaiseLocalEvent(ref ev);

        QueueDel(ent.Comp.Device);
        RemComp<AiHijackInProgressComponent>(ent);
    }

    private void TellAi(EntityUid ai, LocId text)
    {
        if (!TryComp<ActorComponent>(ai, out var actor))
            return;

        var message = Loc.GetString(text);
        var wrapped = Loc.GetString("chat-manager-server-wrap-message", ("message", message));
        _chat.ChatMessageToOne(ChatChannel.Server, message, wrapped, default, false, actor.PlayerSession.Channel, colorOverride: Color.Red);
    }
}
