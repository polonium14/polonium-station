using System.Linq;
using Content.Shared.Buckle.Components;
using Content.Shared.Climbing.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Physics;
using Content.Shared.Placeable;
using Robust.Shared.Map.Components;

namespace Content.Server._Polonium.Restaurant;

public sealed partial class RestaurantSystem
{
    private static readonly Vector2i[] Neighbors = [Vector2i.Up, Vector2i.Right, Vector2i.Down, Vector2i.Left];

    /// <summary>
    /// How soon after laying the seats out they may be laid out again.
    /// </summary>
    private static readonly TimeSpan ArrangeDelay = TimeSpan.FromSeconds(8);

    private readonly record struct SeatSpot(Vector2i Tile, Vector2i TableTile, EntityUid? Chair, bool HasTable);

    /// <summary>
    /// Lays the free seats out again: on chairs facing tables, then on other chairs next to tables,
    /// then on free floor next to tables, and with no tables at all on any chair. Only in the portal's own room.
    /// </summary>
    private void ArrangeSeats(Entity<RestaurantPortalComponent> portal)
    {
        portal.Comp.NextArrange = _timing.CurTime + ArrangeDelay;

        var taken = new HashSet<Vector2i>();
        foreach (var seat in portal.Comp.Seats.ToArray())
        {
            if (TryComp<RestaurantSeatComponent>(seat, out var comp) && comp.Guest != null)
                taken.Add(_transform.GetGridOrMapTilePosition(seat));
            else
                DeleteSeat(portal, seat);
        }

        var portalXform = Transform(portal);
        if (portalXform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var venue = Proto.Index(portal.Comp.Venue);
        foreach (var spot in FindSpots((gridUid, grid), portal, venue.SeatRange))
        {
            if (portal.Comp.Seats.Count >= venue.MaxSeats)
                break;

            if (!taken.Add(spot.Tile))
                continue;

            var seat = SpawnAtPosition(portal.Comp.SeatPrototype, _map.GridTileToLocal(gridUid, grid, spot.Tile));
            var comp = EnsureComp<RestaurantSeatComponent>(seat);
            comp.Portal = portal;
            comp.Chair = spot.Chair;
            comp.TableTile = spot.TableTile;
            comp.HasTable = spot.HasTable;
            portal.Comp.Seats.Add(seat);
        }
    }

    private List<SeatSpot> FindSpots(Entity<MapGridComponent> grid, EntityUid portal, int range)
    {
        var facing = new List<SeatSpot>();
        var beside = new List<SeatSpot>();
        var floor = new List<SeatSpot>();
        var other = new List<SeatSpot>();

        var start = _map.TileIndicesFor(grid, Transform(portal).Coordinates);
        foreach (var tile in GetRoom(grid, start, range))
        {
            // Nobody sits in the way out of the portal.
            if (tile == start)
                continue;

            var chair = GetFreeChair(grid, tile);
            if (chair is { } chairUid)
            {
                var front = tile + Transform(chairUid).LocalRotation.GetCardinalDir().ToIntVec();
                if (IsTable(grid, front))
                {
                    facing.Add(new SeatSpot(tile, front, chair, true));
                    continue;
                }

                other.Add(new SeatSpot(tile, front, chair, false));
            }

            foreach (var offset in Neighbors)
            {
                if (!IsTable(grid, tile + offset))
                    continue;

                (chair != null ? beside : floor).Add(new SeatSpot(tile, tile + offset, chair, true));
                break;
            }
        }

        facing.AddRange(beside);
        if (facing.Count > 0)
            return facing;

        return floor.Count > 0 ? floor : other;
    }

    /// <summary>
    /// Floor a guest can reach from the portal without going through a door, the nearest first.
    /// </summary>
    private List<Vector2i> GetRoom(Entity<MapGridComponent> grid, Vector2i start, int range)
    {
        var room = new List<Vector2i> { start };
        var seen = new HashSet<Vector2i> { start };

        for (var i = 0; i < room.Count; i++)
        {
            foreach (var offset in Neighbors)
            {
                var tile = room[i] + offset;
                var distance = tile - start;
                if (Math.Max(Math.Abs(distance.X), Math.Abs(distance.Y)) > range || !seen.Add(tile))
                    continue;

                if (IsFloor(grid, tile))
                    room.Add(tile);
            }
        }

        return room;
    }

    private bool IsFloor(Entity<MapGridComponent> grid, Vector2i tile)
    {
        if (!_map.TryGetTileRef(grid, grid, tile, out var tileRef) || _turf.IsSpace(tileRef.Tile))
            return false;

        // An open door doesn't block the tile, but the room ends there.
        var anchored = _map.GetAnchoredEntities(grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (HasComp<DoorComponent>(uid))
                return false;
        }

        return !_turf.IsTileBlocked(tileRef, CollisionGroup.MobMask);
    }

    private bool IsTable(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntities(grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            // Lockers and machines hold things too, but only tables can be climbed.
            if (HasComp<PlaceableSurfaceComponent>(uid) && HasComp<ClimbableComponent>(uid))
                return true;
        }

        return false;
    }

    private EntityUid? GetFreeChair(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = _map.GetAnchoredEntities(grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is { } chair && IsFreeChair(chair))
                return chair;
        }

        return null;
    }

    private bool IsFreeChair(EntityUid uid)
    {
        return TryComp<StrapComponent>(uid, out var strap)
               && strap.Enabled
               && strap.Position == StrapPosition.Stand
               && strap.BuckledEntities.Count == 0;
    }

    /// <summary>
    /// Whether a guest can still take the seat: the chair wasn't moved or taken by the crew, and the table is still there.
    /// </summary>
    private bool IsSeatUsable(Entity<RestaurantSeatComponent> seat)
    {
        var xform = Transform(seat);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var gridComp))
            return false;

        Entity<MapGridComponent> grid = (gridUid, gridComp);
        var tile = _map.TileIndicesFor(grid, xform.Coordinates);

        if (seat.Comp.HasTable && !IsTable(grid, seat.Comp.TableTile))
            return false;

        return seat.Comp.Chair is { } chair ? GetFreeChair(grid, tile) == chair : IsFloor(grid, tile);
    }

    private void DeleteSeats(Entity<RestaurantPortalComponent> portal)
    {
        foreach (var seat in portal.Comp.Seats.ToArray())
        {
            DeleteSeat(portal, seat);
        }
    }

    private void DeleteSeat(Entity<RestaurantPortalComponent> portal, EntityUid seat)
    {
        portal.Comp.Seats.Remove(seat);
        QueueDel(seat);
    }
}
