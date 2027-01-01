using Content.Server.Administration.Logs;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Emp;
using Content.Shared.Eye;
using Content.Shared.FixedPoint;
using Content.Shared.Ghost.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.SubFloor;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// The life of a pulse demon: healing and starving, hiding, and what happens when it dies.
/// </summary>
public sealed partial class PulseDemonSystem : SharedPulseDemonSystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedEmpSystem _emp = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private SharedSubFloorHideSystem _subFloor = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private VisibilitySystem _visibility = default!;

    private const CollisionGroup ExposedLayer = CollisionGroup.Opaque | CollisionGroup.BulletImpassable;

    /// <summary>
    /// How many tiles around a dead demon are searched for a place for what it drops.
    /// </summary>
    private const int DropRange = 2;

    /// <summary>
    /// The demon's own damage goes through everything that protects a hidden one.
    /// </summary>
    private bool _ownDamage;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PulseDemonComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<PulseDemonComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<PulseDemonComponent, BeforeDamageChangedEvent>(OnBeforeDamage);
        SubscribeLocalEvent<PulseDemonComponent, GettingAttackedAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<PulseDemonComponent, EmpPulseEvent>(OnEmp);
        SubscribeLocalEvent<PulseDemonComponent, MobStateChangedEvent>(OnMobState);
        SubscribeLocalEvent<GetVisMaskEvent>(OnGetVisMask);

        InitializeAbilities();
        InitializeControl();
        InitializeShocks();
        InitializeSpeech();
        InitializeUpgrades();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PulseDemonComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var demon, out var xform))
        {
            if (!_mobState.IsAlive(uid))
                continue;

            var ent = new Entity<PulseDemonComponent>(uid, demon);
            Scan(ent, xform);

            if (demon.NextCycle > _timing.CurTime)
                continue;

            demon.NextCycle = _timing.CurTime + demon.CycleTime;
            Cycle(ent);
        }

        UpdateOverloads();
    }

    private void OnMapInit(Entity<PulseDemonComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextCycle = _timing.CurTime + ent.Comp.CycleTime;
        _eye.RefreshVisibilityMask(ent.Owner);
        _alerts.ShowAlert(ent.Owner, ent.Comp.ChargeAlert);
        UpdateLight(ent);
        UpdateCover(ent, false);
    }

    private void OnShutdown(Entity<PulseDemonComponent> ent, ref ComponentShutdown args)
    {
        LeaveCable(ent);
        StopCamera(ent);
        foreach (var apc in ent.Comp.HijackedApcs)
        {
            RemCompDeferred<PulseDemonHijackedApcComponent>(apc);
        }
    }

    #region Health

    private void Cycle(Entity<PulseDemonComponent> ent)
    {
        var powered = HasPower(ent);
        if (powered)
        {
            Heal(ent);
            if (ent.Comp.Machine is { } machine)
            {
                if (ent.Comp.Draining)
                    Drain(ent, machine);
            }
            else if (ent.Comp.CableChargePerCycle > 0f && _consumerQuery.TryComp(ent, out var consumer))
            {
                ChangeCharge(ent, ent.Comp.CableChargePerCycle * Math.Min(1f, consumer.ReceivedPower / consumer.DrawRate));
            }
        }
        else if (!Starve(ent))
        {
            return;
        }

        SetAlert(ent, ent.Comp.NoPowerAlert, !powered);
        SetAlert(ent, ent.Comp.NoRegenAlert, ent.Comp.RegenBlockedUntil > _timing.CurTime);
    }

    private void Heal(Entity<PulseDemonComponent> ent)
    {
        if (ent.Comp.RegenBlockedUntil > _timing.CurTime || !TryComp<DamageableComponent>(ent, out var damageable))
            return;

        var damage = _damageable.GetTotalDamage((ent, damageable));
        if (ent.Comp.Machine == null)
            damage -= GetMaxHealth(ent) * (1f - ent.Comp.CableHealLimit);

        var heal = FixedPoint2.Min(damage, ent.Comp.HealthRegen);
        if (heal <= 0)
            return;

        _ownDamage = true;
        _damageable.HealEvenly((ent, damageable), -heal);
        _ownDamage = false;
    }

    /// <returns>False if it did not survive.</returns>
    private bool Starve(Entity<PulseDemonComponent> ent)
    {
        var outside = ent.Comp.Cable == null && ent.Comp.Machine == null;

        // Without a cable there is nothing to hold it together, unless it learned to do that by itself.
        if (outside && !ent.Comp.SelfSustaining)
        {
            Hurt(ent, GetMaxHealth(ent));
            return _mobState.IsAlive(ent);
        }

        Hurt(ent, outside ? ent.Comp.HealthLoss * 2 : ent.Comp.HealthLoss);
        return _mobState.IsAlive(ent);
    }

    /// <summary>
    /// Damage that nothing protects from.
    /// </summary>
    private void Hurt(Entity<PulseDemonComponent> ent, FixedPoint2 amount)
    {
        if (amount <= 0)
            return;

        var damage = new DamageSpecifier();
        damage.DamageDict[ent.Comp.StarvationDamage] = amount;

        _ownDamage = true;
        _damageable.ChangeDamage(ent.Owner, damage, true, false, ignoreGlobalModifiers: true);
        _ownDamage = false;
    }

    private FixedPoint2 GetMaxHealth(EntityUid uid)
    {
        return _threshold.TryGetDeadThreshold(uid, out var health) ? health.Value : FixedPoint2.Zero;
    }

    private void OnBeforeDamage(Entity<PulseDemonComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (ent.Comp.Hidden && !_ownDamage)
            args.Cancelled = true;
    }

    private void OnAttackAttempt(Entity<PulseDemonComponent> ent, ref GettingAttackedAttemptEvent args)
    {
        if (ent.Comp.Hidden)
            args.Cancelled = true;
    }

    private void OnEmp(Entity<PulseDemonComponent> ent, ref EmpPulseEvent args)
    {
        if (!_mobState.IsAlive(ent))
            return;

        args.Affected = true;
        ent.Comp.RegenBlockedUntil = _timing.CurTime + ent.Comp.EmpRegenBlock;
        SetAlert(ent, ent.Comp.NoRegenAlert, true);
        _audio.PlayPvs(ent.Comp.WailSound, ent);
        _popup.PopupEntity(Loc.GetString("pulse-demon-emp"), ent, ent, PopupType.LargeCaution);

        Hurt(ent, FixedPoint2.Max(ent.Comp.EmpDamage, GetMaxHealth(ent) * ent.Comp.EmpHealthPart));
    }

    private void OnMobState(Entity<PulseDemonComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || TerminatingOrDeleted(ent))
            return;

        var coords = Transform(ent).Coordinates;
        _audio.PlayPvs(ent.Comp.WailSound, coords);
        _popup.PopupCoordinates(Loc.GetString("pulse-demon-death"), coords, PopupType.MediumCaution);
        Spawn(ent.Comp.DeathEffect, coords);
        Spawn(ent.Comp.DeathDrop, GetDropCoordinates(coords));

        var range = Math.Clamp(ent.Comp.Charge / ent.Comp.DeathEmpChargePerTile, ent.Comp.DeathEmpRange.X, ent.Comp.DeathEmpRange.Y);
        // An EMP is often what kills it. The overload with entity coordinates can't be used inside of another pulse.
        _emp.EmpPulse(_transform.ToMapCoordinates(coords), range, ent.Comp.EmpEnergy, ent.Comp.EmpDuration);

        // Nothing is left of it that anyone could revive. Its player becomes a ghost.
        QueueDel(ent);
    }

    /// <summary>
    /// The nearest place that isn't in a wall, because that is where demons like to hide.
    /// </summary>
    private EntityCoordinates GetDropCoordinates(EntityCoordinates coords)
    {
        if (_transform.GetGrid(coords) is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return coords;

        var center = Map.LocalToTile(gridUid, grid, coords);
        var best = coords;
        var bestDistance = int.MaxValue;
        for (var x = -DropRange; x <= DropRange; x++)
        {
            for (var y = -DropRange; y <= DropRange; y++)
            {
                var tile = center + new Vector2i(x, y);
                var distance = x * x + y * y;
                if (distance >= bestDistance
                    || !Map.TryGetTileRef(gridUid, grid, tile, out var tileRef)
                    || Turf.IsSpace(tileRef)
                    || Turf.IsTileBlocked(tileRef, CollisionGroup.Impassable))
                    continue;

                best = Map.GridTileToLocal(gridUid, grid, tile);
                bestDistance = distance;
            }
        }

        return best;
    }

    #endregion

    #region Hiding

    /// <summary>
    /// Ghosts and people with a t-ray scanner see hidden demons.
    /// </summary>
    private void OnGetVisMask(ref GetVisMaskEvent args)
    {
        if (HasComp<PulseDemonComponent>(args.Entity))
            args.VisibilityMask |= (int) (VisibilityFlags.PulseDemon | VisibilityFlags.Subfloor);
        else if (HasComp<GhostComponent>(args.Entity) || HasComp<TRayScannerUserComponent>(args.Entity))
            args.VisibilityMask |= (int) VisibilityFlags.PulseDemon;
    }

    private void Reveal(Entity<PulseDemonComponent> ent, TimeSpan time)
    {
        var until = _timing.CurTime + time;
        if (until <= ent.Comp.RevealedUntil)
            return;

        ent.Comp.RevealedUntil = until;
        UpdateCover(ent, false);
    }

    private void UpdateCover(Entity<PulseDemonComponent> ent, bool covered)
    {
        var hidden = covered && ent.Comp.RevealedUntil <= _timing.CurTime;
        if (hidden == ent.Comp.Hidden && ent.Comp.LastGrid != null)
            return;

        ent.Comp.Hidden = hidden;
        _visibility.SetLayer(ent.Owner, (ushort) (hidden ? VisibilityFlags.PulseDemon : VisibilityFlags.Normal));

        if (TryComp<FixturesComponent>(ent, out var fixtures) && fixtures.Fixtures.TryGetValue(ent.Comp.BodyFixture, out var body))
            _physics.SetCollisionLayer(ent, ent.Comp.BodyFixture, body, hidden ? 0 : (int) ExposedLayer, fixtures);
    }

    private void UpdateLight(Entity<PulseDemonComponent> ent)
    {
        var radius = MathHelper.Lerp(ent.Comp.LightRadius.X, ent.Comp.LightRadius.Y, Math.Min(1f, ent.Comp.Charge / ent.Comp.LightFullCharge));
        _light.SetRadius(ent, radius);
    }

    #endregion

    private void SetAlert(EntityUid uid, ProtoId<AlertPrototype> alert, bool show)
    {
        if (show)
            _alerts.ShowAlert(uid, alert);
        else
            _alerts.ClearAlert(uid, alert);
    }

    private Entity<PulseDemonRoleComponent>? GetRole(EntityUid uid)
    {
        return _mind.TryGetMind(uid, out var mind, out _) && _role.MindHasRole<PulseDemonRoleComponent>(mind, out var role)
            ? (role.Value.Owner, role.Value.Comp2)
            : null;
    }
}
