using System.Linq;
using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Eye;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Robust.Shared.Map;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Voidwalker;

public sealed partial class VoidwalkerSystem
{
    [Dependency] private TurfSystem _turf = default!;

    /// <summary>
    /// How close a nebula has to be to dive into it or to drag somebody through it.
    /// </summary>
    private const float NebulaRange = 0.9f;

    private void InitializeDive()
    {
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerDiveActionEvent>(OnDive);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerDiveDoAfterEvent>(OnDiveDone);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerSurfaceDoAfterEvent>(OnSurfaceDone);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerNebulaJumpActionEvent>(OnNebulaJump);
    }

    private void OnDive(Entity<VoidwalkerComponent> ent, ref VoidwalkerDiveActionEvent args)
    {
        if (args.Handled || _container.IsEntityInContainer(ent))
            return;

        args.Handled = true;
        if (ent.Comp.Diving)
        {
            if (CanSurface(ent))
                StartHidden(ent, ent.Comp.SurfaceTime, new VoidwalkerSurfaceDoAfterEvent());
            else
                Warn(ent, "voidwalker-surface-blocked");

            return;
        }

        if (FindNebula(Transform(ent).Coordinates) != null)
            StartHidden(ent, ent.Comp.NebulaDiveTime, new VoidwalkerDiveDoAfterEvent());
        else if (IsInSpace(Transform(ent).Coordinates))
            StartHidden(ent, ent.Comp.DiveTime, new VoidwalkerDiveDoAfterEvent());
        else
            Warn(ent, "voidwalker-dive-blocked");
    }

    private void OnDiveDone(Entity<VoidwalkerComponent> ent, ref VoidwalkerDiveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Diving || _container.IsEntityInContainer(ent))
            return;

        args.Handled = true;
        var coordinates = Transform(ent).Coordinates;
        if (FindNebula(coordinates) is { } nebula)
        {
            QueueDel(nebula);
        }
        else if (!IsInSpace(coordinates))
        {
            Warn(ent, "voidwalker-dive-blocked");
            return;
        }

        _realm.StopPulling(ent);
        _audio.PlayPvs(ent.Comp.DiveSound, coordinates);
        SetDiving(ent, true);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):walker} dived under the station at {coordinates}");
    }

    private void OnSurfaceDone(Entity<VoidwalkerComponent> ent, ref VoidwalkerSurfaceDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !ent.Comp.Diving)
            return;

        args.Handled = true;
        if (!CanSurface(ent))
        {
            Warn(ent, "voidwalker-surface-blocked");
            return;
        }

        SetDiving(ent, false);
        _audio.PlayPvs(ent.Comp.DiveSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):walker} came out at {Transform(ent).Coordinates}");
    }

    /// <summary>
    /// Goes through the nebulae on this map one after another.
    /// </summary>
    private void OnNebulaJump(Entity<VoidwalkerComponent> ent, ref VoidwalkerNebulaJumpActionEvent args)
    {
        if (args.Handled)
            return;

        if (!ent.Comp.Diving)
        {
            Warn(ent, "voidwalker-jump-not-diving");
            return;
        }

        var nebulae = new List<EntityUid>();
        var query = EntityQueryEnumerator<NebulaVomitComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == Transform(ent).MapID)
                nebulae.Add(uid);
        }

        if (nebulae.Count == 0)
        {
            Warn(ent, "voidwalker-jump-none");
            return;
        }

        nebulae.Sort();
        var next = nebulae.FirstOrNull(uid => ent.Comp.LastNebula is not { } last || uid.CompareTo(last) > 0) ?? nebulae[0];
        ent.Comp.LastNebula = next;
        _transform.SetCoordinates(ent, Transform(next).Coordinates);
        args.Handled = true;
    }

    protected override void DivingChanged(Entity<VoidwalkerComponent> ent)
    {
        base.DivingChanged(ent);

        _visibility.SetLayer(ent.Owner, (ushort) (ent.Comp.Diving ? VisibilityFlags.VoidDive : VisibilityFlags.Normal));
        _actions.SetToggled(ent.Comp.DiveActionEntity, ent.Comp.Diving);
        if (ent.Comp.Diving)
            _stealth.SetEnabled(ent, false);
    }

    /// <summary>
    /// Out of a nebula or into space, as long as nothing stands there.
    /// </summary>
    private bool CanSurface(EntityUid uid)
    {
        var coordinates = Transform(uid).Coordinates;
        if (!_turf.TryGetTileRef(coordinates, out var tile))
            return true;

        if (_turf.IsTileBlocked(tile.Value, CollisionGroup.FlyingMobMask))
            return false;

        return _turf.IsSpace(tile.Value) || FindNebula(coordinates) != null;
    }

    private EntityUid? FindNebula(EntityCoordinates coordinates)
    {
        _nebulae.Clear();
        _lookup.GetEntitiesInRange(coordinates, NebulaRange, _nebulae);
        foreach (var nebula in _nebulae)
        {
            if (!TerminatingOrDeleted(nebula) && !EntityManager.IsQueuedForDeletion(nebula))
                return nebula;
        }

        return null;
    }

    /// <summary>
    /// Starts a do-after that only the walker sees, so it does not give it away.
    /// </summary>
    private void StartHidden(Entity<VoidwalkerComponent> ent, TimeSpan delay, DoAfterEvent ev)
    {
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, delay, ev, ent)
        {
            Hidden = true,
            BreakOnMove = true,
            BreakOnDamage = true,
            RequireCanInteract = false,
        });
    }
}
