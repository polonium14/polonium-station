using System.Numerics;
using Content.Server.Decals;
using Content.Server.Radio.EntitySystems;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Charges.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Pinpointer;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Closing off a crime scene: chalk outlines, the detective's barriers and the security projector's crime zone.
/// </summary>
public sealed partial class CrimeSceneSystem : EntitySystem
{
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    /// <summary>
    /// Decals are placed by their bottom left corner.
    /// </summary>
    private static readonly Vector2 DecalOffset = new(-0.5f, -0.5f);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ChalkComponent, BeforeRangedInteractEvent>(OnChalkInteract);
        SubscribeLocalEvent<ChalkComponent, ChalkOutlineDoAfterEvent>(OnOutlineDone);

        SubscribeLocalEvent<CrimeBarrierProjectorComponent, BeforeRangedInteractEvent>(OnBarrierInteract);
        SubscribeLocalEvent<CrimeBarrierProjectorComponent, CrimeBarrierDoAfterEvent>(OnBarrierDone);
        SubscribeLocalEvent<CrimeBarrierProjectorComponent, UseInHandEvent>(OnBarrierUse);
        SubscribeLocalEvent<CrimeBarrierProjectorComponent, ComponentShutdown>(OnBarrierShutdown);

        SubscribeLocalEvent<CrimeZoneProjectorComponent, GetItemActionsEvent>(OnGetZoneAction);
        SubscribeLocalEvent<CrimeZoneProjectorComponent, ToggleCrimeZoneEvent>(OnToggleZone);
        SubscribeLocalEvent<CrimeZoneProjectorComponent, ComponentShutdown>(OnZoneShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CrimeZoneProjectorComponent>();
        while (query.MoveNext(out var uid, out var zone))
        {
            if (zone.EndTime is not { } end || end > _timing.CurTime)
                continue;

            ClearZone(zone);
            _popup.PopupEntity(Loc.GetString("crime-zone-expired"), uid);
        }
    }

    #region Chalk

    private void OnChalkInteract(Entity<ChalkComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach
            || args.Target is not { } target
            || target == args.User
            || !HasComp<MobStateComponent>(target)
            || !_standing.IsDown(target))
            return;

        args.Handled = true;
        if (_charges.IsEmpty(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("crayon-interact-not-enough-left-text"), ent, args.User);
            return;
        }

        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new ChalkOutlineDoAfterEvent(), ent, target: target, used: ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });

        if (started)
        {
            _popup.PopupEntity(Loc.GetString("chalk-outline-start",
                    ("user", Identity.Entity(args.User, EntityManager)),
                    ("target", Identity.Entity(target, EntityManager))),
                target);
        }
    }

    private void OnOutlineDone(Entity<ChalkComponent> ent, ref ChalkOutlineDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || _charges.IsEmpty(ent.Owner))
            return;

        args.Handled = true;
        var coords = _transform.GetMoverCoordinates(target);
        if (!_decals.TryAddDecal(ent.Comp.Outline, coords.Offset(DecalOffset), out _, ent.Comp.Color, cleanable: true))
        {
            _popup.PopupEntity(Loc.GetString("chalk-outline-bad-surface"), target, args.User);
            return;
        }

        _charges.TryUseCharge(ent.Owner);
        _adminLog.Add(LogType.CrayonDraw, LogImpact.Low, $"{ToPrettyString(args.User):user} drew an outline around {ToPrettyString(target):target}");
    }

    #endregion

    #region Barriers

    private void OnBarrierInteract(Entity<CrimeBarrierProjectorComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled || !args.CanReach)
            return;

        if (args.Target is { } target && ent.Comp.Barriers.Remove(target))
        {
            args.Handled = true;
            QueueDel(target);
            return;
        }

        // Clicks on things (tables, lockers, bags) are for those things, a barrier goes on bare ground.
        if (args.Target != null)
            return;

        args.Handled = true;
        ent.Comp.Barriers.RemoveAll(uid => TerminatingOrDeleted(uid));
        if (ent.Comp.Barriers.Count >= ent.Comp.MaxBarriers)
        {
            _popup.PopupEntity(Loc.GetString("crime-barrier-limit", ("max", ent.Comp.MaxBarriers)), ent, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new CrimeBarrierDoAfterEvent(GetNetCoordinates(args.ClickLocation)), ent, used: ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        });
    }

    private void OnBarrierDone(Entity<CrimeBarrierProjectorComponent> ent, ref CrimeBarrierDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Barriers.Count >= ent.Comp.MaxBarriers)
            return;

        args.Handled = true;
        var coords = GetCoordinates(args.Coordinates);
        if (!_turf.TryGetTileRef(coords, out var tile)
            || tile.Value.Tile.IsEmpty
            || _turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask))
        {
            _popup.PopupEntity(Loc.GetString("crime-barrier-blocked"), ent, args.User);
            return;
        }

        ent.Comp.Barriers.Add(Spawn(ent.Comp.Barrier, _turf.GetTileCenter(tile.Value)));
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} put up a shocking crime scene barrier at {coords}");
    }

    private void OnBarrierUse(Entity<CrimeBarrierProjectorComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ClearBarriers(ent.Comp);
        _popup.PopupEntity(Loc.GetString("crime-barrier-cleared"), ent, args.User);
    }

    private void OnBarrierShutdown(Entity<CrimeBarrierProjectorComponent> ent, ref ComponentShutdown args)
    {
        ClearBarriers(ent.Comp);
    }

    private void ClearBarriers(CrimeBarrierProjectorComponent projector)
    {
        foreach (var barrier in projector.Barriers)
        {
            QueueDel(barrier);
        }

        projector.Barriers.Clear();
    }

    #endregion

    #region Crime zone

    private void OnGetZoneAction(Entity<CrimeZoneProjectorComponent> ent, ref GetItemActionsEvent args)
    {
        args.AddAction(ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnToggleZone(Entity<CrimeZoneProjectorComponent> ent, ref ToggleCrimeZoneEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.Performer;
        if (ent.Comp.EndTime != null)
        {
            ClearZone(ent.Comp);
            _popup.PopupEntity(Loc.GetString("crime-zone-off"), user, user);
            return;
        }

        if (ent.Comp.NextUse > _timing.CurTime)
        {
            var left = (int) Math.Ceiling((ent.Comp.NextUse - _timing.CurTime).TotalSeconds);
            _popup.PopupEntity(Loc.GetString("crime-zone-cooldown", ("seconds", left)), user, user);
            return;
        }

        var xform = Transform(user);
        if (xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
        {
            _popup.PopupEntity(Loc.GetString("crime-zone-no-floor"), user, user);
            return;
        }

        PlaceFrame(ent.Comp, (grid, gridComp), _map.TileIndicesFor(grid, gridComp, xform.Coordinates));
        ent.Comp.NextUse = _timing.CurTime + ent.Comp.Cooldown;
        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;

        _audio.PlayPvs(ent.Comp.Sound, user);
        _popup.PopupEntity(Loc.GetString("crime-zone-leave"), user, PopupType.MediumCaution);
        var message = Loc.GetString("crime-zone-announcement",
            ("user", Identity.Name(user, EntityManager)),
            ("location", _navMap.GetNearestBeaconString(user, true)));
        _radio.SendRadioMessage(ent, message, ent.Comp.Channel, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} announced a crime zone");
    }

    /// <summary>
    /// The outline of a square around the tile. Sprites of the frame face outwards.
    /// </summary>
    private void PlaceFrame(CrimeZoneProjectorComponent zone, Entity<MapGridComponent> grid, Vector2i center)
    {
        var radius = zone.Radius;
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                var onSide = Math.Abs(x) == radius;
                var onTop = Math.Abs(y) == radius;
                if (!onSide && !onTop)
                    continue;

                var tile = _map.GetTileRef(grid, center + new Vector2i(x, y));
                if (tile.Tile.IsEmpty || _turf.IsTileBlocked(tile, CollisionGroup.Impassable))
                    continue;

                Direction direction;
                if (onSide && onTop)
                {
                    direction = y > 0
                        ? x > 0 ? Direction.North : Direction.East
                        : x > 0 ? Direction.South : Direction.West;
                }
                else if (onTop)
                {
                    direction = y > 0 ? Direction.North : Direction.South;
                }
                else
                {
                    direction = x > 0 ? Direction.East : Direction.West;
                }

                var sign = Spawn(onSide && onTop ? zone.Corner : zone.Side, _turf.GetTileCenter(tile));
                _transform.SetLocalRotation(sign, direction.ToAngle());
                zone.Signs.Add(sign);
            }
        }
    }

    private void OnZoneShutdown(Entity<CrimeZoneProjectorComponent> ent, ref ComponentShutdown args)
    {
        ClearZone(ent.Comp);
    }

    private void ClearZone(CrimeZoneProjectorComponent zone)
    {
        foreach (var sign in zone.Signs)
        {
            QueueDel(sign);
        }

        zone.Signs.Clear();
        zone.EndTime = null;
    }

    #endregion
}
