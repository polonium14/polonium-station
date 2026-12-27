using Content.Server.Administration;
using Content.Server.Chat.Systems;
using Content.Server.Station.Systems;
using Content.Server.Stealth;
using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Bed.Sleep;
using Content.Shared.Charges.Systems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Electrocution;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Examine;
using Content.Shared.Eye;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Voidwalker;

/// <summary>
/// The voidwalker. The mechanics and the numbers come from the voidwalker of tgstation,
/// ported to AquilaStation in aq33/AquilaStation#423 (AGPL-3.0).
/// </summary>
public sealed partial class VoidwalkerSystem : SharedVoidwalkerSystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityTableSystem _table = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;
    [Dependency] private ServerStealthSystem _stealth = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private VisibilitySystem _visibility = default!;
    [Dependency] private VoidGlassSystem _glass = default!;
    [Dependency] private VoidRealmSystem _realm = default!;

    private static readonly TimeSpan ShockPopupCooldown = TimeSpan.FromSeconds(2);

    private readonly HashSet<Entity<ElectrifiedComponent>> _grilles = new();
    private readonly HashSet<Entity<NebulaVomitComponent>> _nebulae = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoidwalkerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<VoidwalkerComponent, GetVisMaskEvent>(OnGetVisMask);
        SubscribeLocalEvent<VoidwalkerComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<VoidwalkerComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<VoidwalkerComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerCamouflageActionEvent>(OnCamouflage);

        InitializeDive();
        InitializeAbilities();
        InitializeKidnap();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<VoidwalkerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (_mobState.IsDead(uid))
                continue;

            var ent = new Entity<VoidwalkerComponent>(uid, comp);
            var inSpace = !comp.Diving && IsInSpace(xform.Coordinates);

            _stealth.SetEnabled(uid, comp.CamouflageOn && inSpace && _timing.CurTime >= comp.RevealedUntil);
            Heal(ent, inSpace);

            if (!comp.Diving)
                WalkThroughGlass(ent, xform);
        }
    }

    private void OnMapInit(Entity<VoidwalkerComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.DiveActionEntity, ent.Comp.DiveAction);
        foreach (var action in ent.Comp.Actions)
        {
            _actions.AddAction(ent, action);
        }

        _actions.AddAction(ent, ref ent.Comp.ConvertActionEntity, ent.Comp.ConvertAction);
        _eye.RefreshVisibilityMask(ent.Owner);
    }

    /// <summary>
    /// The walker has to see itself while it is under the station.
    /// </summary>
    private void OnGetVisMask(Entity<VoidwalkerComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= (int) VisibilityFlags.VoidDive;
    }

    #region Glass

    /// <summary>
    /// Leaves soft glass behind and tells the walker's client which grilles have power in them.
    /// </summary>
    private void WalkThroughGlass(Entity<VoidwalkerComponent> ent, TransformComponent xform)
    {
        if (_timing.CurTime >= ent.Comp.NextGrilleCheck)
        {
            ent.Comp.NextGrilleCheck = _timing.CurTime + ent.Comp.GrilleCheckInterval;
            CheckGrilles(ent, xform);
        }

        if (!TryComp<MapGridComponent>(xform.GridUid, out var grid))
        {
            ent.Comp.LastGrid = null;
            return;
        }

        var gridUid = xform.GridUid.Value;
        var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        if (ent.Comp.LastGrid == gridUid && ent.Comp.LastTile == tile)
            return;

        // The old tile as well, because glass on its edge is left only now.
        if (ent.Comp.LastGrid == gridUid)
            _glass.SoftenTile((gridUid, grid), ent.Comp.LastTile, ent.Comp.SoftGlassTime);

        _glass.SoftenTile((gridUid, grid), tile, ent.Comp.SoftGlassTime);
        ent.Comp.LastGrid = gridUid;
        ent.Comp.LastTile = tile;
    }

    private void CheckGrilles(Entity<VoidwalkerComponent> ent, TransformComponent xform)
    {
        _grilles.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, ent.Comp.GrilleCheckRange, _grilles, LookupFlags.Static);
        foreach (var grille in _grilles)
        {
            if (!_glass.IsGlass(grille))
                continue;

            if (_glass.IsLive(grille))
                EnsureComp<LiveGrilleComponent>(grille);
            else
                RemComp<LiveGrilleComponent>(grille);
        }
    }

    private void OnStartCollide(Entity<VoidwalkerComponent> ent, ref StartCollideEvent args)
    {
        if (!HasComp<LiveGrilleComponent>(args.OtherEntity) || _timing.CurTime < ent.Comp.NextShockPopup)
            return;

        ent.Comp.NextShockPopup = _timing.CurTime + ShockPopupCooldown;
        Warn(ent, "voidwalker-grille-live");
    }

    #endregion

    #region Camouflage

    private void OnCamouflage(Entity<VoidwalkerComponent> ent, ref VoidwalkerCamouflageActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.CamouflageOn = !ent.Comp.CamouflageOn;
        _actions.SetToggled(args.Action.AsNullable(), !ent.Comp.CamouflageOn);
        Notify(ent, ent.Comp.CamouflageOn ? "voidwalker-camouflage-on" : "voidwalker-camouflage-off");
    }

    /// <summary>
    /// Shows the walker for a while, even in space.
    /// </summary>
    private void Reveal(Entity<VoidwalkerComponent> ent)
    {
        ent.Comp.RevealedUntil = _timing.CurTime + ent.Comp.RevealTime;
        _stealth.SetEnabled(ent, false);
    }

    #endregion

    #region Body

    private void Heal(Entity<VoidwalkerComponent> ent, bool inSpace)
    {
        if (_timing.CurTime < ent.Comp.NextHeal)
            return;

        ent.Comp.NextHeal = _timing.CurTime + ent.Comp.HealInterval;
        if (inSpace)
            _damageable.TryChangeDamage(ent.Owner, ent.Comp.SpaceHealing, true, false);
    }

    private void OnDamageChanged(Entity<VoidwalkerComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.DamageDelta is not { } delta || TerminatingOrDeleted(ent))
            return;

        Reveal(ent);

        if (delta.TryGetDamageInGroup(ProtoMan.Index(ent.Comp.ChippingDamageGroup), out var chipping)
            && chipping >= ent.Comp.ChippingDamage)
        {
            DropShards(ent, ent.Comp.ChippedShards);
        }
    }

    private void OnMobStateChanged(Entity<VoidwalkerComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || TerminatingOrDeleted(ent))
            return;

        _audio.PlayPvs(ent.Comp.ShatterSound, Transform(ent).Coordinates);
        _popup.PopupCoordinates(Loc.GetString("voidwalker-shatters", ("walker", ent.Owner)), Transform(ent).Coordinates, PopupType.LargeCaution);
        DropShards(ent, ent.Comp.Remains);
        QueueDel(ent);
    }

    private void DropShards(Entity<VoidwalkerComponent> ent, EntityTableSelector? table)
    {
        if (table == null)
            return;

        foreach (var shard in _table.GetSpawns(table))
        {
            SpawnNextToOrDrop(shard, ent);
        }
    }

    #endregion

    private void Warn(EntityUid uid, LocId message)
    {
        _popup.PopupEntity(Loc.GetString(message), uid, uid, PopupType.SmallCaution);
    }

    private void Notify(EntityUid uid, LocId message)
    {
        _popup.PopupEntity(Loc.GetString(message), uid, uid);
    }
}
