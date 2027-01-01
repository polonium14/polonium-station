using System.Numerics;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Replicator.Colossus;

/// <summary>
/// The teleporting pulse and the converting sweep of the colossus.
/// </summary>
public sealed partial class ReplicatorColossusAbilitySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private ReplicatorColossusGunSystem _gun = default!;
    [Dependency] private ReplicatorConversionSystem _conversion = default!;
    [Dependency] private ReplicatorRecallImmunitySystem _recallImmunity = default!;
    [Dependency] private ReplicatorTeleportPreySystem _teleportPrey = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorColossusPulseComponent, ReplicatorColossusPulseActionEvent>(OnPulse);
        SubscribeLocalEvent<ReplicatorColossusPulseComponent, ReplicatorColossusPulseDoAfterEvent>(OnPulseDoAfter);
        SubscribeLocalEvent<ReplicatorColossusSweepComponent, ReplicatorColossusSweepActionEvent>(OnSweep);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ReplicatorColossusSweepComponent>();
        while (query.MoveNext(out var sweep))
        {
            if (sweep.Pending.Count == 0)
                continue;

            foreach (var pending in sweep.Pending)
            {
                if (pending.Time <= now && TryComp<MapGridComponent>(pending.Grid, out var grid))
                    _conversion.ConvertTile((pending.Grid, grid), pending.Indices, sweep.Conversion);
            }

            sweep.Pending.RemoveAll(pending => pending.Time <= now);
        }
    }

    private void OnPulse(Entity<ReplicatorColossusPulseComponent> ent, ref ReplicatorColossusPulseActionEvent args)
    {
        if (args.Handled || !CanUseAbilities(ent, popup: true))
            return;

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.Delay, new ReplicatorColossusPulseDoAfterEvent(), ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DamageThreshold = ent.Comp.DamageThreshold,
            NeedHand = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        args.Handled = true;

        if (ent.Comp.ChargeEffect is { } effect)
            ent.Comp.ChargeEffectEntity = SpawnAttachedTo(effect, new EntityCoordinates(ent, Vector2.Zero));

        _audio.PlayPvs(ent.Comp.ChargeSound, ent);
    }

    private void OnPulseDoAfter(Entity<ReplicatorColossusPulseComponent> ent, ref ReplicatorColossusPulseDoAfterEvent args)
    {
        QueueDel(ent.Comp.ChargeEffectEntity);
        ent.Comp.ChargeEffectEntity = null;

        if (args.Handled || args.Cancelled || !CanUseAbilities(ent))
            return;

        args.Handled = true;
        _gun.Drain(ent.Owner, ent.Comp.AmmoDrain);

        var coordinates = Transform(ent).Coordinates;
        if (ent.Comp.Effect is { } effect)
            SpawnAttachedTo(effect, coordinates);

        _audio.PlayPvs(ent.Comp.Sound, ent);

        _mobs.Clear();
        _lookup.GetEntitiesInRange(coordinates, ent.Comp.Radius, _mobs);
        foreach (var mob in _mobs)
        {
            if (mob.Owner == ent.Owner
                || HasComp<ReplicatorComponent>(mob)
                || _mobState.IsDead(mob, mob.Comp)
                || _recallImmunity.IsWarded(mob)
                || !_teleportPrey.TryTeleport(ent.Owner, mob))
                continue;

            if (ent.Comp.ArrivalEffect is { } arrival)
                SpawnAttachedTo(arrival, Transform(mob).Coordinates);

            _popup.PopupEntity(Loc.GetString("replicator-colossus-pulse-target"), mob, mob, PopupType.Medium);
        }
    }

    private void OnSweep(Entity<ReplicatorColossusSweepComponent> ent, ref ReplicatorColossusSweepActionEvent args)
    {
        if (args.Handled || !CanUseAbilities(ent, popup: true))
            return;

        var xform = Transform(ent);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            _popup.PopupEntity(Loc.GetString("replicator-construction-fail-no-floor"), ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;
        _gun.Drain(ent.Owner, ent.Comp.AmmoDrain);

        var now = _timing.CurTime;
        var origin = _transform.GetWorldPosition(xform);
        var startAngle = _transform.GetWorldRotation(xform);
        var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var reach = (int) MathF.Ceiling(ent.Comp.Radius);

        for (var x = -reach; x <= reach; x++)
        {
            for (var y = -reach; y <= reach; y++)
            {
                var indices = center + new Vector2i(x, y);
                var offset = _map.GridTileToWorldPos(gridUid, grid, indices) - origin;
                if (offset.Length() > ent.Comp.Radius)
                    continue;

                // Every tile waits until the beam, which makes one full turn, comes around to it.
                var turn = offset.LengthSquared() < 0.01f
                    ? 0.0
                    : (offset.ToWorldAngle() - startAngle).Reduced().FlipPositive().Theta / MathF.Tau;

                ent.Comp.Pending.Add(new ReplicatorColossusPendingConversion(now + ent.Comp.Duration * turn, gridUid, indices));
            }
        }

        if (ent.Comp.Effect is { } effect)
        {
            var beam = SpawnAttachedTo(effect, xform.Coordinates);
            var sweepEffect = EnsureComp<ReplicatorColossusSweepEffectComponent>(beam);
            sweepEffect.StartTime = now;
            sweepEffect.Duration = ent.Comp.Duration;
            sweepEffect.StartAngle = startAngle;
            Dirty(beam, sweepEffect);
        }

        _audio.PlayPvs(ent.Comp.Sound, ent);
    }

    private bool CanUseAbilities(EntityUid uid, bool popup = false)
    {
        if (!HasComp<ReplicatorColossusLinkedComponent>(uid) && !HasComp<ReplicatorColossusDisarmedComponent>(uid))
            return true;

        if (popup)
            _popup.PopupEntity(Loc.GetString("replicator-colossus-disarmed"), uid, uid, PopupType.SmallCaution);

        return false;
    }
}
