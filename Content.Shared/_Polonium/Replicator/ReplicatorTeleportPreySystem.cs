using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Teleportation.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Replicator;

/// <summary>
/// Lets replicators throw incapacitated targets far away from the hive.
/// </summary>
public sealed partial class ReplicatorTeleportPreySystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private ReplicatorRecallImmunitySystem _recallImmunity = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRandomGridTeleportSystem _randomGridTeleport = default!;
    [Dependency] private SharedReplicatorModuleSystem _modules = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<ReplicatorNestComponent>> _nearbyNests = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorTeleportPreyComponent, ReplicatorTeleportPreyActionEvent>(OnTeleportPrey);
        SubscribeLocalEvent<ReplicatorTeleportPreyComponent, ReplicatorTeleportPreyDoAfterEvent>(OnTeleportPreyDoAfter);
    }

    private void OnTeleportPrey(Entity<ReplicatorTeleportPreyComponent> ent, ref ReplicatorTeleportPreyActionEvent args)
    {
        if (args.Handled)
            return;

        if (GetStartBlocker(ent, args.Target) is { } blocker)
        {
            _popup.PopupEntity(Loc.GetString(blocker), ent, ent);
            return;
        }

        var delay = ent.Comp.Delay * _modules.GetModifiers(ent.Owner).TeleportDelayMultiplier;
        var doAfter = new DoAfterArgs(EntityManager, ent, delay, new ReplicatorTeleportPreyDoAfterEvent(), ent, target: args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
        {
            _popup.PopupEntity(Loc.GetString("replicator-teleport-prey-fail-busy"), ent, ent);
            return;
        }

        args.Handled = true;
    }

    private void OnTeleportPreyDoAfter(Entity<ReplicatorTeleportPreyComponent> ent, ref ReplicatorTeleportPreyDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (args.Target is not { } target || Deleted(target))
        {
            _popup.PopupEntity(Loc.GetString("replicator-teleport-prey-fail-target-gone"), ent, ent);
            return;
        }

        if (GetTargetBlocker(target) is { } blocker)
        {
            _popup.PopupEntity(Loc.GetString(blocker), ent, ent);
            return;
        }

        var modifiers = _modules.GetModifiers(ent.Owner);
        if (!TryTeleport(ent.AsNullable(),
                target,
                ent.Comp.ParalyzeDuration + modifiers.TeleportParalyzeBonus,
                ent.Comp.ImmunityDuration * modifiers.TeleportImmunityMultiplier))
        {
            _popup.PopupEntity(Loc.GetString("replicator-teleport-prey-fail-no-space"), ent, ent);
            return;
        }

        _popup.PopupEntity(Loc.GetString("replicator-teleport-prey-success"), ent, ent);
        _popup.PopupEntity(Loc.GetString("replicator-teleport-prey-success-target"), target, target, PopupType.Medium);
    }

    private LocId? GetStartBlocker(Entity<ReplicatorTeleportPreyComponent> ent, EntityUid target)
    {
        if (HasComp<ReplicatorComponent>(target))
            return "replicator-teleport-prey-fail-replicator";

        if (HasComp<ReplicatorNestComponent>(target))
            return "replicator-teleport-prey-fail-nest";

        if (GetTargetBlocker(target) is { } blocker)
            return blocker;

        if (!_mobState.IsAlive(target))
            return "replicator-teleport-prey-fail-dead";

        var userXform = Transform(ent);
        var targetXform = Transform(target);
        if (userXform.GridUid == null || userXform.GridUid != targetXform.GridUid)
            return "replicator-teleport-prey-fail-grid";

        if (!_transform.InRange((ent, userXform), (target, targetXform), ent.Comp.TargetRange))
            return "replicator-teleport-prey-fail-range";

        return null;
    }

    private LocId? GetTargetBlocker(EntityUid target)
    {
        if (!HasComp<StunnedComponent>(target) && !HasComp<KnockedDownComponent>(target))
            return "replicator-teleport-prey-fail-not-incapacitated";

        if (_recallImmunity.IsImmune(target))
            return "replicator-teleport-prey-fail-immune";

        if (_recallImmunity.IsWarded(target))
            return "replicator-teleport-prey-fail-warded";

        return null;
    }

    /// <summary>
    /// Throws the target away from the replicator, then leaves it paralyzed and immune to the next recall for a while.
    /// The durations come from the replicator's component when they are not given.
    /// </summary>
    public bool TryTeleport(Entity<ReplicatorTeleportPreyComponent?> ent, EntityUid target, TimeSpan? paralyze = null, TimeSpan? immunity = null)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return false;

        if (TryComp<PullableComponent>(target, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(target, pullable);

        if (!TryTeleportAway((ent, ent.Comp), target))
            return false;

        _stun.TryAddParalyzeDuration(target, paralyze ?? ent.Comp.ParalyzeDuration, visualized: true);
        _recallImmunity.Apply(target, immunity ?? ent.Comp.ImmunityDuration);
        _audio.PlayPvs(ent.Comp.Sound, target);
        return true;
    }

    private bool TryTeleportAway(Entity<ReplicatorTeleportPreyComponent> ent, EntityUid target)
    {
        var origin = Transform(ent).Coordinates;
        var scale = GetScale(ent);
        var clearance = ent.Comp.NestClearance * scale;
        var maxRange = ent.Comp.MaxRange * scale;
        var step = ent.Comp.RangeStep * scale;
        var min = ent.Comp.RadiusMin * scale;
        var max = MathF.Min(ent.Comp.RadiusMax * scale, maxRange);

        while (true)
        {
            if (_randomGridTeleport.TryTeleportEntity(target, origin, min, max, filter: coords => FarFromNests(coords, clearance)))
                return true;

            if (max >= maxRange || step <= 0)
                return false;

            min = max;
            max = MathF.Min(max + step, maxRange);
        }
    }

    private float GetScale(Entity<ReplicatorTeleportPreyComponent> ent)
    {
        if (ent.Comp.FullGridSize <= 0 || !TryComp<MapGridComponent>(Transform(ent).GridUid, out var grid))
            return 1f;

        var bounds = grid.LocalAABB;
        return Math.Clamp(MathF.Max(bounds.Width, bounds.Height) / ent.Comp.FullGridSize, ent.Comp.MinScale, 1f);
    }

    private bool FarFromNests(EntityCoordinates coords, float clearance)
    {
        _nearbyNests.Clear();
        _lookup.GetEntitiesInRange(_transform.ToMapCoordinates(coords), clearance, _nearbyNests);
        return _nearbyNests.Count == 0;
    }
}

public sealed partial class ReplicatorTeleportPreyActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class ReplicatorTeleportPreyDoAfterEvent : SimpleDoAfterEvent;
