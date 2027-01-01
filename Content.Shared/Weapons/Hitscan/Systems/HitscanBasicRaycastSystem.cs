// SPDX-FileCopyrightText: 2025 beck-thompson <107373427+beck-thompson@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 ArtisticRoomba <145879011+ArtisticRoomba@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Nikita (Nick) <174215049+nikitosych@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Pieter-Jan Briers <pieterjan.briers+git@gmail.com>
// SPDX-FileCopyrightText: 2026 taydeo <tay@funkystation.org>
// SPDX-FileCopyrightText: 2026 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq; // Polonium
using System.Numerics;
using Content.Shared._Polonium.Projectiles;
using Content.Shared._Polonium.Weapons.Hitscan;
using Content.Shared._Polonium.Weapons.Ranged; // Polonium
using Content.Shared._RMC14.Weapons.Ranged.Prediction;
using Content.Shared.Administration.Logs;
using Content.Shared.Damage.Components;
using Content.Shared.Database;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Shared.Weapons.Hitscan.Systems;

public sealed partial class HitscanBasicRaycastSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private ISharedAdminLogManager _log = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private SharedGunPredictionSystem _gunPrediction = default!;
    [Dependency] private LaunchOverlapSystem _launchOverlap = default!; // Polonium

    [Dependency] private EntityQuery<HitscanBasicVisualsComponent> _visualsQuery = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HitscanBasicRaycastComponent, HitscanTraceEvent>(OnHitscanFired);
    }

    private void OnHitscanFired(Entity<HitscanBasicRaycastComponent> ent, ref HitscanTraceEvent args)
    {
        var shooter = args.Shooter ?? args.Gun;
        var mapCords = _transform.ToMapCoordinates(args.FromCoordinates);
        var ray = new CollisionRay(mapCords.Position, args.ShotDirection, (int) ent.Comp.CollisionMask);
        var rayCastResults = _physics.IntersectRay(mapCords.MapId, ray, ent.Comp.MaxDistance, shooter, false)
            .Where(hit => !PassesThrough(hit.HitEntity, shooter)); // Polonium: some targets let the shooter's rays through

        var target = args.Target;
        var shotDirection = args.ShotDirection; // Polonium
        // If you are in a container, use the raycast result
        // Otherwise:
        //  1.) Hit the first entity that you targeted.
        //  2.) Hit the first entity that doesn't require you to aim at it specifically to be hit.
        // Polonium: a ray from inside a body hits it at zero distance, only count that body if it is in front (#1204)
        var result = _container.IsEntityOrParentInContainer(shooter)
            ? rayCastResults.FirstOrNull(hit => CanHit(hit.HitEntity)) // Polonium: CanHit
            : rayCastResults.FirstOrNull(hit => (hit.HitEntity == target // Polonium: CanHit
                                                || CompOrNull<RequireProjectileTargetComponent>(hit.HitEntity)?.Active != true
                                                && (hit.Distance > 0f || _launchOverlap.InLineOfFire(mapCords.Position, shotDirection, hit.HitEntity)))
                                                && CanHit(hit.HitEntity));

        var distanceTried = result?.Distance ?? ent.Comp.MaxDistance;

        // Do visuals without an event. They should always happen and putting it on the attempt event is weird!
        // If more stuff gets added here, it should probably be turned into an event.
        FireEffects(args.FromCoordinates, distanceTried, args.ShotDirection.ToAngle(), ent.Owner, args.Gun, args.Shooter, result?.HitEntity); // Polonium

        // Admin logging
        if (result?.HitEntity != null)
        {
            _log.Add(LogType.HitScanHit,
                $"{ToPrettyString(shooter):user} hit {ToPrettyString(result.Value.HitEntity):target}"
                + $" using {ToPrettyString(args.Gun):entity}.");
        }

        var data = new HitscanRaycastFiredData
        {
            ShotDirection = args.ShotDirection,
            Gun = args.Gun,
            Hitscan = ent.Owner,
            Shooter = args.Shooter,
            HitEntity = result?.HitEntity,
        };

        var attemptEvent = new AttemptHitscanRaycastFiredEvent { Data = data };
        RaiseLocalEvent(ent, ref attemptEvent);

        if (attemptEvent.Cancelled)
            return;

        var hitEvent = new HitscanRaycastFiredEvent { Data = data };
        RaiseLocalEvent(ent, ref hitEvent);

        if (data.HitEntity != null)
        {
            var strikeEvent = new HitscanRaycastStrikeEvent { Data = data };
            RaiseLocalEvent(data.HitEntity.Value, ref strikeEvent);
        }
    }

    // Polonium: the target can dodge, then the shot flies on
    private bool CanHit(EntityUid target)
    {
        var ev = new HitscanHitAttemptEvent();
        RaiseLocalEvent(target, ref ev);
        return !ev.Cancelled;
    }
    // Polonium end

    // Polonium
    private bool PassesThrough(EntityUid target, EntityUid shooter)
    {
        var ev = new HitscanPassAttemptEvent(shooter);
        RaiseLocalEvent(target, ref ev);
        return ev.Passes;
    }

    /// <summary>
    /// Create visual effects for the fired hitscan weapon.
    /// </summary>
    /// <param name="fromCoordinates">Location to start the effect.</param>
    /// <param name="distance">Distance of the hitscan shot.</param>
    /// <param name="shotAngle">Angle of the shot.</param>
    /// <param name="hitscanUid">The hitscan entity itself.</param>
    /// <param name="gun">The gun that fired this hitscan.</param>
    /// <param name="shooter">Optional shooter, excluded from the network broadcast when predicting.</param>
    /// <param name="hitEntity">Entity the shot hit, it gets the impact effects.</param>
    private void FireEffects(
        EntityCoordinates fromCoordinates,
        float distance,
        Angle shotAngle,
        EntityUid hitscanUid,
        EntityUid gun,
        EntityUid? shooter = null,
        EntityUid? hitEntity = null)
    {
        if (distance == 0 || !_visualsQuery.TryComp(hitscanUid, out var vizComp))
            return;

        var fromXform = Transform(fromCoordinates.EntityId);

        // We'll get the effects relative to the grid / map of the firer
        // Look you could probably optimise this a bit with redundant transforms at this point.

        var gridUid = fromXform.GridUid;
        if (gridUid != fromCoordinates.EntityId && TryComp(gridUid, out TransformComponent? gridXform))
        {
            var (_, gridRot, gridInvMatrix) = _transform.GetWorldPositionRotationInvMatrix(gridXform);
            var map = _transform.ToMapCoordinates(fromCoordinates);
            fromCoordinates = new EntityCoordinates(gridUid.Value, Vector2.Transform(map.Position, gridInvMatrix));
            shotAngle -= gridRot;
        }
        else
        {
            shotAngle -= _transform.GetWorldRotation(fromXform);
        }

        // Polonium start: the client places the flashes itself to animate the beam (port from Starlight)
        var ev = new SharedGunSystem.HitscanEvent
        {
            Origin = GetNetCoordinates(fromCoordinates),
            Angle = shotAngle,
            Distance = distance,
            MuzzleFlash = vizComp.MuzzleFlash,
            TravelFlash = vizComp.TravelFlash,
            ImpactFlash = vizComp.ImpactFlash,
            HitEntity = GetNetEntity(hitEntity),
            LightColor = vizComp.LightColor,
            LightRadius = vizComp.LightRadius,
        };
        // Polonium end

        // Clients cannot RaiseNetworkEvent with a Filter. During gun prediction, raise locally so the shooter still sees the hitscan
        if (_netManager.IsClient)
        {
            RaiseLocalEvent(ev);
            return;
        }

        var filter = Filter.Pvs(fromCoordinates, entityMan: EntityManager);
        if (_gunPrediction.GunPrediction &&
            !HasComp<GunIgnorePredictionComponent>(gun) &&
            shooter != null &&
            TryComp(shooter, out ActorComponent? actor))
        {
            filter.RemovePlayer(actor.PlayerSession);
        }

        RaiseNetworkEvent(ev, filter);
    }
}
