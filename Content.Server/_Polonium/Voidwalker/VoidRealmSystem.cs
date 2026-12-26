using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Atmos;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle;
using Content.Shared.Damage.Systems;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Spawners.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Components;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Voidwalker;

/// <summary>
/// The void kidnapped people are taken to. Its rule is that everybody comes back: when their time is up,
/// when something pulls them out of their wisp early, and when the wisp or the whole map is deleted.
/// </summary>
public sealed partial class VoidRealmSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SleepingSystem _sleeping = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly EntProtoId RealmPrototype = "PoloniumVoidRealm";

    /// <summary>
    /// How many random station tiles are tried before falling back to a spawn point.
    /// </summary>
    private const int ReturnAttempts = 200;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoidRealmComponent, EntityTerminatingEvent>(OnRealmTerminating);
        SubscribeLocalEvent<VoidWispComponent, EntityTerminatingEvent>(OnWispTerminating);
        SubscribeLocalEvent<VoidWispComponent, EntRemovedFromContainerMessage>(OnRemovedFromWisp);
        SubscribeLocalEvent<VoidCaptiveComponent, BeforeDamageChangedEvent>(OnCaptiveDamage);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var returned = false;
        var wisps = EntityQueryEnumerator<VoidWispComponent, TransformComponent>();
        while (wisps.MoveNext(out var uid, out var wisp, out var xform))
        {
            if (_timing.CurTime >= wisp.ReturnAt)
            {
                // There is nothing to go back to. Deleting the wisp now would delete the person as well.
                if (!ReturnCaptive((uid, wisp)))
                {
                    wisp.ReturnAt = _timing.CurTime + RetryDelay;
                    continue;
                }

                QueueDel(uid);
                returned = true;
                continue;
            }

            if (TryComp<VoidRealmComponent>(xform.MapUid, out var realm))
            {
                LoopAround(uid, realm);
                TouchOrbs((uid, wisp), xform);
            }
        }

        if (returned)
            CloseEmptyRealms();
    }

    private void OnCaptiveDamage(Entity<VoidCaptiveComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Damage.AnyPositive())
            args.Cancelled = true;
    }

    #region Taking

    /// <summary>
    /// Heals a person enough to wake up and sends them to the void as a wisp.
    /// </summary>
    /// <param name="victim">The person.</param>
    /// <param name="damageLeft">What part of the damage that knocks them out they keep.</param>
    public bool TryTake(EntityUid victim, float damageLeft)
    {
        _buckle.TryUnbuckle(victim, null, popup: false);
        StopPulling(victim);

        var origin = Transform(victim).Coordinates;
        var station = _station.GetOwningStation(victim) ?? _station.GetStationInMap(Transform(victim).MapID);
        var realm = EnsureRealm();
        var wispUid = Spawn(realm.Comp.Wisp, new MapCoordinates(RandomPosition(realm), Transform(realm).MapID));
        var wisp = Comp<VoidWispComponent>(wispUid);
        var container = _container.EnsureContainer<Container>(wispUid, VoidWispComponent.ContainerId);
        if (!_container.Insert(victim, container))
        {
            Del(wispUid);
            CloseEmptyRealms();
            return false;
        }

        wisp.Captive = victim;
        wisp.Origin = origin;
        wisp.Station = station;
        wisp.ReturnAt = _timing.CurTime + wisp.Stay;

        EnsureComp<VoidCaptiveComponent>(victim).Wisp = wispUid;
        _mover.SetRelay(victim, wispUid);
        Mend(victim, damageLeft);
        EnsureComp<VoidedComponent>(victim);
        SpawnOrbs(realm);

        _popup.PopupEntity(Loc.GetString("void-realm-arrived"), victim, victim, PopupType.LargeCaution);
        return true;
    }

    private void Mend(EntityUid victim, float damageLeft)
    {
        var total = _damageable.GetTotalDamage(victim);
        if (_threshold.TryGetIncapThreshold(victim, out var limit) && total > limit.Value * damageLeft)
            _damageable.HealDistributed(victim, limit.Value * damageLeft - total);

        if (TryComp<BloodstreamComponent>(victim, out var bloodstream))
        {
            _bloodstream.TryModifyBleedAmount((victim, bloodstream), -bloodstream.BleedAmount);
            _bloodstream.TryRegulateBloodLevel((victim, bloodstream), bloodstream.BloodReferenceSolution.MaxVolume);
        }

        _status.TryRemoveStatusEffect(victim, SleepingSystem.StatusEffectForcedSleeping);
        _sleeping.TryWaking(victim, true);
        _status.TryRemoveStatusEffect(victim, SharedStunSystem.StunId);
        _stun.ForceStandUp(victim, false);
    }

    private Entity<VoidRealmComponent> EnsureRealm()
    {
        var query = EntityQueryEnumerator<VoidRealmComponent>();
        while (query.MoveNext(out var existing, out var existingComp))
        {
            if (!TerminatingOrDeleted(existing) && !EntityManager.IsQueuedForDeletion(existing))
                return (existing, existingComp);
        }

        var uid = _map.CreateMap();
        EntityManager.AddComponents(uid, ProtoMan.Index(RealmPrototype));

        var air = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
        air.AdjustMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
        air.AdjustMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
        _atmosphere.SetMapAtmosphere(uid, false, air);
        return (uid, Comp<VoidRealmComponent>(uid));
    }

    private void SpawnOrbs(Entity<VoidRealmComponent> realm)
    {
        var count = 0;
        var query = EntityQueryEnumerator<VoidOrbComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            // A void that is being deleted can still have its own.
            if (xform.MapUid == realm.Owner)
                count++;
        }

        for (; count < realm.Comp.Orbs; count++)
        {
            Spawn(realm.Comp.Orb, new MapCoordinates(RandomPosition(realm), Transform(realm).MapID));
        }
    }

    private Vector2 RandomPosition(Entity<VoidRealmComponent> realm)
    {
        var size = realm.Comp.HalfSize - 1f;
        return _random.NextVector2Box(-size, -size, size, size);
    }

    #endregion

    #region Being there

    private void LoopAround(EntityUid wisp, VoidRealmComponent realm)
    {
        var position = _transform.GetWorldPosition(wisp);
        var looped = new Vector2(Loop(position.X, realm.HalfSize), Loop(position.Y, realm.HalfSize));
        if (looped != position)
            _transform.SetWorldPosition(wisp, looped);
    }

    private static float Loop(float value, float half)
    {
        if (value > half)
            return -half;

        return value < -half ? half : value;
    }

    private void TouchOrbs(Entity<VoidWispComponent> wisp, TransformComponent xform)
    {
        var orbs = EntityQueryEnumerator<VoidOrbComponent, TransformComponent>();
        while (orbs.MoveNext(out var uid, out var orb, out var orbXform))
        {
            if (orbXform.MapID != xform.MapID
                || (_transform.GetWorldPosition(orbXform) - _transform.GetWorldPosition(xform)).LengthSquared() > wisp.Comp.OrbRange * wisp.Comp.OrbRange)
            {
                continue;
            }

            _damageable.HealEvenly(wisp.Comp.Captive, -orb.Healing);
            _popup.PopupEntity(Loc.GetString("void-realm-orb"), wisp, wisp.Comp.Captive);
            QueueDel(uid);
        }
    }

    #endregion

    #region Coming back

    /// <summary>
    /// Something took the person out of their wisp, for example an admin. If they are still here, their time is up.
    /// </summary>
    private void OnRemovedFromWisp(Entity<VoidWispComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == VoidWispComponent.ContainerId)
            ent.Comp.ReturnAt = _timing.CurTime;
    }

    private void OnWispTerminating(Entity<VoidWispComponent> ent, ref EntityTerminatingEvent args)
    {
        ReturnCaptive(ent);
        CloseEmptyRealms();
    }

    private void OnRealmTerminating(Entity<VoidRealmComponent> ent, ref EntityTerminatingEvent args)
    {
        Evacuate(ent);
    }

    /// <summary>
    /// Takes everything out of the wisp and lets the person go. They can be out already, or be somebody else by now.
    /// </summary>
    /// <returns>False if somebody had to stay, because there is no place left to send them to.</returns>
    private bool ReturnCaptive(Entity<VoidWispComponent> wisp)
    {
        var captive = wisp.Comp.Captive;
        if (TryComp<VoidCaptiveComponent>(captive, out var captivity) && captivity.Wisp == wisp.Owner)
        {
            RemComp<VoidCaptiveComponent>(captive);
            RemComp<RelayInputMoverComponent>(captive);
        }

        var everybody = true;
        if (_container.TryGetContainer(wisp, VoidWispComponent.ContainerId, out var container))
        {
            foreach (var contained in container.ContainedEntities.ToArray())
            {
                everybody &= SendBack(contained, wisp.Comp.Station, wisp.Comp.Origin);
            }
        }

        // Out of the wisp, but still in the void.
        if (!TerminatingOrDeleted(captive) && HasComp<VoidRealmComponent>(Transform(captive).MapUid))
            everybody &= SendBack(captive, wisp.Comp.Station, wisp.Comp.Origin);

        return everybody;
    }

    private bool SendBack(EntityUid uid, EntityUid? station, EntityCoordinates origin)
    {
        if (TerminatingOrDeleted(uid))
            return true;

        if (FindReturnPoint(station, origin) is not { } destination)
            return false;

        if (_container.TryGetContainingContainer((uid, null, null), out var container))
            _container.Remove(uid, container, reparent: false, force: true);

        _transform.SetCoordinates(uid, destination);
        _transform.AttachToGridOrMap(uid);
        _popup.PopupEntity(Loc.GetString("void-realm-returned"), uid, uid, PopupType.Medium);
        return true;
    }

    /// <summary>
    /// Deletes the void once the last kidnapped person has left it.
    /// </summary>
    private void CloseEmptyRealms()
    {
        var wisps = EntityQueryEnumerator<VoidWispComponent>();
        while (wisps.MoveNext(out var uid, out _))
        {
            if (!TerminatingOrDeleted(uid) && !EntityManager.IsQueuedForDeletion(uid))
                return;
        }

        var realms = EntityQueryEnumerator<VoidRealmComponent>();
        while (realms.MoveNext(out var uid, out _))
        {
            if (!TerminatingOrDeleted(uid))
                QueueDel(uid);
        }
    }

    /// <summary>
    /// Sends home everything on the map that isn't a part of it: people, ghosts and whatever fell out of somebody's hands.
    /// </summary>
    private void Evacuate(EntityUid realm)
    {
        var children = new List<EntityUid>();
        var enumerator = Transform(realm).ChildEnumerator;
        while (enumerator.MoveNext(out var child))
        {
            children.Add(child);
        }

        foreach (var child in children)
        {
            if (TryComp<VoidWispComponent>(child, out var wisp))
                ReturnCaptive((child, wisp));
            else if (!HasComp<VoidOrbComponent>(child) && !HasComp<AudioComponent>(child) && !HasComp<TimedDespawnComponent>(child))
                SendBack(child, null, EntityCoordinates.Invalid);
        }
    }

    /// <summary>
    /// A random safe tile of the station, then a spawn point, then the place the person was taken from.
    /// Null only when there is nothing left to go back to, like at the end of the round.
    /// </summary>
    public EntityCoordinates? FindReturnPoint(EntityUid? station, EntityCoordinates origin)
    {
        if (station is not { } home || TerminatingOrDeleted(home))
        {
            var stations = _station.GetStations();
            home = stations.Count > 0 ? stations[0].Owner : EntityUid.Invalid;
        }

        var grid = home.IsValid() ? _station.GetLargestGrid(home) : null;
        if (grid is { } gridUid && !TerminatingOrDeleted(gridUid) && TryComp<MapGridComponent>(gridUid, out var gridComp))
        {
            if (FindSafeTile((gridUid, gridComp)) is { } safe)
                return safe;

            var spawns = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
            while (spawns.MoveNext(out _, out var spawn, out var xform))
            {
                if (spawn.SpawnType == SpawnPointType.LateJoin && xform.GridUid == gridUid)
                    return xform.Coordinates;
            }
        }

        return origin.IsValid(EntityManager) && !TerminatingOrDeleted(origin.EntityId) ? origin : null;
    }

    private EntityCoordinates? FindSafeTile(Entity<MapGridComponent> grid)
    {
        var bounds = grid.Comp.LocalAABB;
        for (var i = 0; i < ReturnAttempts; i++)
        {
            var position = _random.NextVector2Box(bounds.Left, bounds.Bottom, bounds.Right, bounds.Top);
            var tile = _map.LocalToTile(grid, grid.Comp, new EntityCoordinates(grid, position));
            if (!_map.TryGetTileRef(grid, grid.Comp, tile, out var tileRef)
                || _turf.IsSpace(tileRef)
                || _turf.IsTileBlocked(tileRef, CollisionGroup.MobMask)
                || !_atmosphere.IsTileMixtureProbablySafe(grid.Owner, Transform(grid).MapUid ?? EntityUid.Invalid, tile))
            {
                continue;
            }

            return _map.GridTileToLocal(grid, grid.Comp, tile);
        }

        return null;
    }

    #endregion

    /// <summary>
    /// Lets go of whatever this one is pulling and frees it from whoever is pulling it.
    /// </summary>
    public void StopPulling(EntityUid uid)
    {
        if (TryComp<PullerComponent>(uid, out var puller) && TryComp<PullableComponent>(puller.Pulling, out var pulled))
            _pulling.TryStopPull(puller.Pulling.Value, pulled);

        if (TryComp<PullableComponent>(uid, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(uid, pullable);
    }
}
