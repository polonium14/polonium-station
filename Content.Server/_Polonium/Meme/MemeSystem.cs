using Content.Server._Polonium.Body;
using Content.Server._Polonium.Objectives;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Singularity.Events;
using Content.Server.Singularity.EntitySystems;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Meme;
using Content.Shared.Actions;
using Content.Shared.Actions.Events;
using Content.Shared.Administration.Logs;
using Content.Shared.Alert;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Eye;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Jittering;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Meme;

/// <inheritdoc cref="MemeComponent"/>
public sealed partial class MemeSystem : SharedMemeSystem
{
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private AwarenessSystem _awareness = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private HearingSystem _hearing = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MemeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MemeComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<MemeComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<MemeComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<MemeComponent, GetVisMaskEvent>(OnGetVisMask);
        SubscribeLocalEvent<MemeComponent, EventHorizonAttemptConsumeEntityEvent>(EventHorizonSystem.PreventConsume);
        SubscribeLocalEvent<MemeActionComponent, MapInitEvent>(OnActionMapInit);
        SubscribeLocalEvent<MemeActionComponent, ActionPerformedEvent>(OnActionPerformed);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<UnlistedAntagsEvent>(OnUnlistedAntags);

        InitializeHeads();
        InitializeBrain();
        InitializePlayer();
        InitializePhrases();
        InitializeMishearing();
        InitializeSpeech();
        InitializeTraces();
        InitializeGifts();
        InitializePunishments();
        InitializeControl();
        InitializeMedicine();

        CommandBinds.Builder
            .BindBefore(EngineKeyFunctions.Use, new PointerInputCmdHandler(OnUse), typeof(SharedInteractionSystem))
            .Register<MemeSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<MemeSystem>();
    }

    /// <summary>
    /// The anomaly can't touch people, so its clicks don't get as far as an interaction.
    /// </summary>
    private bool OnUse(ICommonSession? session, EntityCoordinates coordinates, EntityUid target)
    {
        if (session?.AttachedEntity is not { } uid || !TryComp<MemeComponent>(uid, out var comp))
            return false;

        if (!HasComp<HumanoidProfileComponent>(target))
            return true;

        if (_transform.InRange(uid, target, comp.PickRange))
            Click((uid, comp), target);
        else if (comp.Host == null)
            Warn(uid, "meme-first-host-far");

        return true;
    }

    /// <summary>
    /// A flying anomaly gets into whoever it clicks on. One in a head has them hear the picked phrase,
    /// or picks them as the one to be misheard if that is what it has in mind.
    /// </summary>
    public void Click(Entity<MemeComponent> ent, EntityUid target)
    {
        if (ent.Comp.Host == null)
            PickHead(ent, target);
        else if (ent.Comp.Trapped)
            Warn(ent, "meme-trapped");
        else if (_ui.IsUiOpen(ent.Owner, MemeUiKey.Mishear))
            TryMishear(ent, target);
        else
            PickListener(ent, target);
    }

    private void OnMapInit(Entity<MemeComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.UpdateInterval;
        _alerts.ShowAlert(ent.Owner, ent.Comp.AttentionAlert);
    }

    private void OnGetVisMask(Entity<MemeComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= (int) VisibilityFlags.Memetic;
    }

    private void OnPlayerAttached(Entity<MemeComponent> ent, ref PlayerAttachedEvent args)
    {
        // Only its own player gets the state, so whoever comes to play it has to be sent all of it.
        Dirty(ent);
        ent.Comp.ChoiceAsked = false;
    }

    private void OnShutdown(Entity<MemeComponent> ent, ref ComponentShutdown args)
    {
        Leave(ent);
        ForgetEveryone(ent);
    }

    /// <summary>
    /// The map is about to be wiped. Losing the host to that is no death to tell the admins about.
    /// </summary>
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _played.Clear();
        var query = AllEntityQuery<MemeComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            Del(uid);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MemeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Entity<MemeComponent> ent = (uid, comp);
            UpdateControl(ent, now);

            if (now < comp.NextUpdate)
                continue;

            comp.NextUpdate = now + comp.UpdateInterval;
            if (!UpdatePlayer(ent, now) || !UpdateHead(ent, now))
                continue;

            TryGiveObjectives(ent);
            AddAttention(ent, GetIncome(ent) * (float) comp.UpdateInterval.TotalMinutes);
            UpdateOrder(ent, now);
            UpdateUis(ent);
        }

        UpdateMishearing(now);
        UpdateListeners(now);
        UpdateTreatment();
        UpdateHealing(now);
        UpdateOffers(now);
    }

    #region Attention

    public void AddAttention(Entity<MemeComponent> ent, float amount)
    {
        var attention = Math.Clamp(ent.Comp.Attention + amount, 0f, ent.Comp.MaxAttention);
        if (MathHelper.CloseTo(attention, ent.Comp.Attention))
            return;

        ent.Comp.Attention = attention;
        Dirty(ent);
    }

    private bool HasAttention(Entity<MemeComponent> ent, float amount)
    {
        if (ent.Comp.Attention >= amount)
            return true;

        Warn(ent, "meme-needs-attention", ("amount", amount));
        return false;
    }

    private void OnActionMapInit(Entity<MemeActionComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Cost > 0f)
            _metaData.SetEntityDescription(ent, Loc.GetString("meme-action-cost", ("description", Description(ent)), ("amount", ent.Comp.Cost)));
    }

    private void OnActionPerformed(Entity<MemeActionComponent> ent, ref ActionPerformedEvent args)
    {
        if (ent.Comp.Cost <= 0f || ent.Comp.PaidOnConsent || !TryComp<MemeComponent>(args.Performer, out var meme))
            return;

        AddAttention((args.Performer, meme), -ent.Comp.Cost);
        UpdateUis((args.Performer, meme));
    }

    /// <summary>
    /// Attention per minute from everyone who carries the anomaly.
    /// </summary>
    public float GetIncome(Entity<MemeComponent> ent)
    {
        var income = ent.Comp.Host is { } host && IsAttentive(host) ? ent.Comp.HostIncome : 0f;
        var query = EntityQueryEnumerator<MemeTraceComponent>();
        while (query.MoveNext(out var uid, out var trace))
        {
            if (trace.Meme != ent.Owner || trace.Depth == MemeDepth.None || !IsAttentive(uid))
                continue;

            income += trace.Depth == MemeDepth.Deep ? ent.Comp.DeepIncome : ent.Comp.LightIncome;
        }

        return income;
    }

    private bool IsAttentive(EntityUid uid)
    {
        return GetState(uid) == MemePersonState.Awake;
    }

    private MemePersonState GetState(EntityUid uid)
    {
        if (HasComp<BrainComponent>(uid))
            return MemePersonState.Bodiless;
        if (_mobState.IsDead(uid))
            return MemePersonState.Dead;
        if (_mobState.IsCritical(uid))
            return MemePersonState.Dying;
        if (IsAbsent(uid))
            return MemePersonState.Absent;
        if (IsShielded(uid))
            return MemePersonState.Shielded;
        if (_awareness.IsUnresponsive(uid))
            return MemePersonState.Asleep;

        return IsMedicated(uid) ? MemePersonState.Medicated : MemePersonState.Awake;
    }

    private bool IsAbsent(EntityUid uid)
    {
        if (!_mind.TryGetMind(uid, out _, out var mind))
            return true;

        return mind.UserId is { } user && !_player.TryGetSessionById(user, out _);
    }

    #endregion

    #region Windows

    private void OnUiOpened(Entity<MemeComponent> ent, ref BoundUIOpenedEvent args)
    {
        // Both wait for a click on someone, so only one of them can be open.
        if (args.UiKey is MemeUiKey.Mishear)
            _ui.CloseUi(ent.Owner, MemeUiKey.Phrases);
        else if (args.UiKey is MemeUiKey.Phrases)
            _ui.CloseUi(ent.Owner, MemeUiKey.Mishear);

        if (args.UiKey is MemeUiKey)
            UpdateUis(ent);
    }

    private void UpdateUis(Entity<MemeComponent> ent)
    {
        if (_ui.IsUiOpen(ent.Owner, MemeUiKey.Phrases))
            _ui.SetUiState(ent.Owner, MemeUiKey.Phrases, GetPhrasesState(ent));

        if (_ui.IsUiOpen(ent.Owner, MemeUiKey.Mishear))
            _ui.SetUiState(ent.Owner, MemeUiKey.Mishear, GetMishearState(ent));

        if (TryComp<MemeMishearingComponent>(ent, out var mishearing))
            UpdateHeldUi((ent, ent, mishearing));

        if (_ui.IsUiOpen(ent.Owner, MemeUiKey.People))
            _ui.SetUiState(ent.Owner, MemeUiKey.People, GetPeopleState(ent));

        if (_ui.IsUiOpen(ent.Owner, MemeUiKey.Choice))
            _ui.SetUiState(ent.Owner, MemeUiKey.Choice, GetChoiceState(ent));
    }

    #endregion

    private void Tell(EntityUid uid, LocId message, params (string, object)[] args)
    {
        _popup.PopupEntity(Loc.GetString(message, args), uid, uid, PopupType.Medium);
    }

    private void Warn(EntityUid uid, LocId message, params (string, object)[] args)
    {
        _popup.PopupEntity(Loc.GetString(message, args), uid, uid, PopupType.SmallCaution);
    }

    private void Inform(EntityUid uid, LocId message, params (string, object)[] args)
    {
        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        var text = Loc.GetString(message, args);
        _chatManager.ChatMessageToOne(ChatChannel.Server,
            text,
            Loc.GetString("chat-manager-server-wrap-message", ("message", text)),
            default,
            false,
            actor.PlayerSession.Channel);
    }

    private void PlayTo(EntityUid uid, SoundSpecifier? sound)
    {
        _audio.PlayGlobal(sound, uid);
    }

    private object NameOf(EntityUid uid)
    {
        return Identity.Entity(uid, EntityManager);
    }
}
