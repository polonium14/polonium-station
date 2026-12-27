using System.Linq;
using Content.Server.Popups;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Spawners.Components;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Random;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Every now and then a vest appears on the arena for whoever gets to it first.
/// </summary>
public sealed partial class GunDeathmatchSystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private PopupSystem _popup = default!;

    private const float PickupClearance = 1f;

    private readonly List<EntityCoordinates> _vestPoints = [];

    private void InitializeVests()
    {
        SubscribeLocalEvent<GunDeathmatchPickupComponent, StartCollideEvent>(OnPickupTouched);
    }

    private void UpdateVests(GunDeathmatchRuleComponent rule)
    {
        var fighters = rule.Contestants.Values.Count(IsPresent);

        // They do not pile up: the next one is on its way only when somebody has taken the last one.
        if (fighters == 0 || Count<GunDeathmatchPickupComponent>() >= Math.Max(fighters / rule.VestFighters, 1))
        {
            rule.VestAwaitedSince = null;
            return;
        }

        rule.VestAwaitedSince ??= Timing.CurTime;
        if (Timing.CurTime < rule.VestAwaitedSince + rule.VestInterval * rule.VestFighters / fighters || PickVestPoint(rule) is not { } point)
            return;

        rule.VestAwaitedSince = null;
        _audio.PlayPvs(rule.VestSound, SpawnAtPosition(rule.Vest, point));
    }

    /// <summary>
    /// A random place where nobody stands and where no vest has appeared just now.
    /// </summary>
    private EntityCoordinates? PickVestPoint(GunDeathmatchRuleComponent rule)
    {
        _vestPoints.Clear();
        var points = EntityQueryEnumerator<GunDeathmatchVestPointComponent, TransformComponent>();
        while (points.MoveNext(out var point, out var xform))
        {
            // One closer to a base would always go to the same team.
            if (xform.MapID == rule.Arena && (point.Middle || rule.Sides.Count == 0))
                _vestPoints.Add(xform.Coordinates);
        }

        // An arena without marked places still has the ones where fighters appear.
        if (_vestPoints.Count == 0)
        {
            var spawns = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
            while (spawns.MoveNext(out var spawn, out var xform))
            {
                if (xform.MapID == rule.Arena && spawn.SpawnType is SpawnPointType.LateJoin or SpawnPointType.Job)
                    _vestPoints.Add(xform.Coordinates);
            }
        }

        var free = _vestPoints
            .Where(point => point != rule.LastVestPoint && !HasPickup(point))
            .Where(point => !rule.Contestants.Values.Any(contestant => contestant.Body is { } body
                && IsFighting(body)
                && _transform.InRange(Transform(body).Coordinates, point, rule.VestClearance)))
            .ToList();
        if (free.Count == 0)
            return null;

        rule.LastVestPoint = _random.Pick(free);
        return rule.LastVestPoint;
    }

    private bool HasPickup(EntityCoordinates place)
    {
        var pickups = EntityQueryEnumerator<GunDeathmatchPickupComponent, TransformComponent>();
        while (pickups.MoveNext(out _, out var xform))
        {
            if (_transform.InRange(xform.Coordinates, place, PickupClearance))
                return true;
        }

        return false;
    }

    private void OnPickupTouched(Entity<GunDeathmatchPickupComponent> ent, ref StartCollideEvent args)
    {
        var fighter = args.OtherEntity;
        if (TerminatingOrDeleted(ent)
            || EntityManager.IsQueuedForDeletion(ent)
            || !HasComp<GunDeathmatchBodyComponent>(fighter)
            || !IsFighting(fighter)
            || _inventory.TryGetSlotEntity(fighter, ent.Comp.Slot, out _))
            return;

        var clothing = SpawnAtPosition(ent.Comp.Clothing, Transform(ent).Coordinates);
        if (!_inventory.TryEquip(fighter, clothing, ent.Comp.Slot, silent: true, force: true))
        {
            Del(clothing);
            return;
        }

        QueueDel(ent);
        _audio.PlayPvs(CompOrNull<ClothingComponent>(clothing)?.EquipSound, fighter);
        _popup.PopupEntity(Loc.GetString("gun-deathmatch-vest-taken"), fighter, fighter);
    }
}
