using Content.Server.Chat.Managers;
using Content.Server.Fluids.EntitySystems;
using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Alert;
using Content.Shared.Body;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Horror;

/// <summary>
/// The eldritch horror: a small parasite that lives in heads, trades chemicals for a ride and lays eggs.
/// The infestation, the chemicals and the eggs are based on the cortical borer of Monolith Station (MPL-2.0).
/// </summary>
public sealed partial class EldritchHorrorSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HealthAnalyzerSystem _analyzer = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly ProtoId<OrganCategoryPrototype> Head = "Head";
    private static readonly ProtoId<OrganCategoryPrototype> Brain = "Brain";
    private static readonly EntProtoId Sugar = "StatusEffectHorrorSugar";

    private const float TossSpeed = 4f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EldritchHorrorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<EldritchHorrorComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<EldritchHorrorComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<EldritchHorrorComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<EldritchHorrorComponent, DamageDealtEvent>(OnDamageDealt, after: [typeof(DamageableSystem)]);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorScanHostActionEvent>(OnScanHost);

        InitializeInfest();
        InitializeFree();
        InitializeFace();
        InitializeChemicals();
        InitializeControl();
        InitializeEggs();
        InitializeSpeech();
    }

    private void OnMapInit(Entity<EldritchHorrorComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextRegen = _timing.CurTime + ent.Comp.RegenInterval;
        foreach (var ability in ent.Comp.Abilities)
        {
            if (_actions.AddAction(ent, ability) is { } action)
                ent.Comp.ActionEntities.Add(action);
        }

        RefreshActions(ent);
        _alerts.ShowAlert(ent.Owner, ent.Comp.ChemicalAlert);
    }

    private void OnShutdown(Entity<EldritchHorrorComponent> ent, ref ComponentShutdown args)
    {
        LetGo(ent);
        if (ent.Comp.Host is not { } host || TerminatingOrDeleted(host))
            return;

        ReleaseControl(ent);
        RemCompDeferred<EldritchHorrorInfestedComponent>(host);
    }

    private void OnMindRemoved(Entity<EldritchHorrorComponent> ent, ref MindRemovedMessage args)
    {
        if (!ent.Comp.Controlling && !TerminatingOrDeleted(ent))
            LeaveHost(ent);
    }

    private void OnMobStateChanged(Entity<EldritchHorrorComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        LetGo(ent);
        _audio.PlayPvs(ent.Comp.DeathSound, ent);
        _puddle.TrySpillAt(ent, ent.Comp.DeathPuddle.Clone(), out _);
    }

    private void OnDamageDealt(Entity<EldritchHorrorComponent> ent, ref DamageDealtEvent args)
    {
        if (!args.AnyPositive || _timing.CurTime < ent.Comp.NextHurt || _mobState.IsDead(ent))
            return;

        ent.Comp.NextHurt = _timing.CurTime + ent.Comp.HurtCooldown;
        _audio.PlayPvs(ent.Comp.HurtSound, ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<EldritchHorrorComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Entity<EldritchHorrorComponent> ent = (uid, comp);
            UpdateControl(ent, now);
            UpdateFace(ent, now);

            if (now < comp.NextRegen)
                continue;

            comp.NextRegen = now + comp.RegenInterval;
            if (comp.Host == null || _mobState.IsDead(uid))
                continue;

            _damageable.HealEvenly(uid, -comp.HostHealing);
            AddChemicals(ent, comp.ChemicalRegen);
        }

        UpdateEggs(now);
        UpdateBlur(now);
    }

    #region Abilities

    private void RefreshActions(Entity<EldritchHorrorComponent> ent)
    {
        if (TerminatingOrDeleted(ent))
            return;

        var state = ent.Comp.Host == null
            ? ent.Comp.Face == null ? HorrorActionState.Free : HorrorActionState.Latched
            : ent.Comp.Controlling ? HorrorActionState.Controlling : HorrorActionState.Infesting;
        var user = state == HorrorActionState.Controlling ? ent.Comp.Host!.Value : ent.Owner;

        foreach (var action in ent.Comp.ActionEntities)
        {
            // Taken away and handed back instead of made anew, so that the cooldowns stay.
            _actions.RemoveAction(action);
            _actions.SetToggled(action, false);
            if (TryComp<HorrorActionComponent>(action, out var comp) && comp.States.HasFlag(state))
                _actions.AddActionDirect(user, action);
        }
    }

    private void OnScanHost(Entity<EldritchHorrorComponent> ent, ref HorrorScanHostActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host || !TryComp<HealthAnalyzerComponent>(ent, out var analyzer))
            return;

        _analyzer.StartScan((ent, analyzer), ent, host);
        args.Handled = true;
    }

    #endregion

    public bool IsSugared(EntityUid host)
    {
        return _status.HasStatusEffect(host, Sugar);
    }

    private bool CanAct(Entity<EldritchHorrorComponent> ent, EntityUid host)
    {
        if (!IsSugared(host))
            return true;

        Warn(ent, "horror-sugar");
        return false;
    }

    private void Toss(EntityUid uid, Angle direction)
    {
        _throwing.TryThrow(uid, direction.ToWorldVec(), TossSpeed, compensateFriction: true, recoil: false, playSound: false);
    }

    private EntityUid GetPlayerBody(Entity<EldritchHorrorComponent> ent)
    {
        return ent.Comp is { Controlling: true, Host: { } host } ? host : ent;
    }

    private void Tell(Entity<EldritchHorrorComponent> ent, LocId message, params (string, object)[] args)
    {
        var body = GetPlayerBody(ent);
        _popup.PopupEntity(Loc.GetString(message, args), body, body, PopupType.Medium);
    }

    private void Warn(Entity<EldritchHorrorComponent> ent, LocId message, params (string, object)[] args)
    {
        var body = GetPlayerBody(ent);
        _popup.PopupEntity(Loc.GetString(message, args), body, body, PopupType.SmallCaution);
    }

    private EntityUid Identified(EntityUid uid)
    {
        return Identity.Entity(uid, EntityManager);
    }
}
