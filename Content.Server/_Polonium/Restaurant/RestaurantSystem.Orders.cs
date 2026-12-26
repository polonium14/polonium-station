using System.Linq;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.Restaurant;
using Content.Shared.Chemistry.Components;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Random.Helpers;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Restaurant;

public sealed partial class RestaurantSystem
{
    private readonly HashSet<EntityUid> _served = new();

    private void PlaceOrder(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest)
    {
        var kind = Proto.Index(guest.Comp.Kind);
        var weights = new Dictionary<ProtoId<RestaurantOrderPrototype>, float>();
        var clothes = new Dictionary<ProtoId<RestaurantOrderPrototype>, EntProtoId>();
        foreach (var (id, weight) in kind.Orders[portal.Comp.Venue])
        {
            if (Proto.Index(id).OpenerSlots is { } slots)
            {
                if (PickOpenerClothing(portal, slots) is not { } worn)
                    continue;

                clothes[id] = worn;
            }

            weights.Add(id, weight);
        }

        // Whoever opened the venue took off everything the guest came for.
        if (weights.Count == 0)
        {
            Leave(portal, guest, served: false);
            return;
        }

        var order = _random.Pick(weights);
        var item = clothes.TryGetValue(order, out var clothing) ? clothing : Proto.Index(order).Item;
        SetOrder(guest, order, item);
        DelayComplaint(guest);

        Say(guest, kind.FoundSeatLines);
        AnnounceOrder(portal, guest, GetOrderName(order, item));
    }

    private void SetOrder(EntityUid guest, ProtoId<RestaurantOrderPrototype>? order, EntProtoId? item)
    {
        if (!TryComp<RestaurantCustomerComponent>(guest, out var customer))
            return;

        customer.Order = order;
        customer.OrderItem = item;
        Dirty(guest, customer);
    }

    private void ClearOrder(EntityUid guest)
    {
        SetOrder(guest, null, null);
    }

    /// <summary>
    /// Looks for the order on the table in front of the guest.
    /// </summary>
    /// <returns>True if the guest was served.</returns>
    private bool CheckTable(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest, Entity<RestaurantSeatComponent> seat)
    {
        if (Transform(seat).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        _served.Clear();
        _lookup.GetLocalEntitiesIntersecting(grid, seat.Comp.TableTile, _served, flags: LookupFlags.Uncontained, gridComp: gridComp);

        EntityUid? wrong = null;
        foreach (var item in _served)
        {
            // Things on the edge of the next table belong to someone else.
            if (_map.TileIndicesFor(grid, gridComp, Transform(item).Coordinates) != seat.Comp.TableTile)
                continue;

            if (IsOrdered(portal, guest, item))
            {
                Serve(portal, guest, item, null);
                return true;
            }

            if (IsMeal(item) && !guest.Comp.Refused.Contains(item) && !IsOrderedByNeighbor(portal, seat, item))
                wrong = item;
        }

        if (wrong != null)
            Refuse(guest, wrong.Value);

        return false;
    }

    private void OnInteractUsing(Entity<RestaurantVisitComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || ent.Comp.Status == RestaurantCustomerStatus.Leaving
            || !TryComp<RestaurantCustomerComponent>(ent, out var customer)
            || customer.Order == null
            || !TryComp<RestaurantPortalComponent>(ent.Comp.Portal, out var portal))
            return;

        if (IsOrdered((ent.Comp.Portal, portal), ent, args.Used))
        {
            args.Handled = true;
            Serve((ent.Comp.Portal, portal), ent, args.Used, args.User);
        }
        else if (IsMeal(args.Used))
        {
            args.Handled = true;
            Refuse(ent, args.Used);
        }
    }

    private void Refuse(Entity<RestaurantVisitComponent> guest, EntityUid item)
    {
        if (guest.Comp.Refused.Add(item))
            Say(guest, Loc.GetString(Proto.Index(guest.Comp.Kind).WrongItemLine));
    }

    /// <summary>
    /// Whether the thing is food or drink that a guest may take for its order.
    /// </summary>
    private bool IsMeal(EntityUid item)
    {
        return TryComp<EdibleComponent>(item, out var edible) && !_ingestion.IsEmpty((item, edible));
    }

    /// <summary>
    /// Whether another guest at the same table waits for this thing.
    /// </summary>
    private bool IsOrderedByNeighbor(Entity<RestaurantPortalComponent> portal, Entity<RestaurantSeatComponent> seat, EntityUid item)
    {
        foreach (var uid in portal.Comp.Seats)
        {
            if (uid != seat.Owner
                && TryComp<RestaurantSeatComponent>(uid, out var other)
                && other.TableTile == seat.Comp.TableTile
                && other.Guest is { } guest
                && IsOrdered(portal, guest, item))
                return true;
        }

        return false;
    }

    private bool IsOrdered(Entity<RestaurantPortalComponent> portal, EntityUid guest, EntityUid item)
    {
        if (!TryComp<RestaurantCustomerComponent>(guest, out var customer)
            || customer.Order is not { } order
            || TerminatingOrDeleted(item)
            || EntityManager.IsQueuedForDeletion(item))
            return false;

        if (Proto.Index(order).Reagent is { } reagent)
            return IsOrderedDrink(portal, item, reagent);

        return MetaData(item).EntityPrototype?.ID == customer.OrderItem?.Id && !IsPartlyEaten(portal, item);
    }

    private bool IsOrderedDrink(RestaurantPortalComponent portal, EntityUid item, string reagent)
    {
        if (!TryGetDrink(item, out var solution) || _openable.IsClosed(item))
            return false;

        var volume = solution.Value.Comp.Solution.GetTotalPrototypeQuantity(reagent);
        return volume >= portal.MinDrinkVolume
               && volume.Float() / solution.Value.Comp.Solution.Volume.Float() >= portal.MinDrinkShare;
    }

    private bool TryGetDrink(EntityUid item, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity<SolutionComponent>? solution)
    {
        solution = null;
        return TryComp<EdibleComponent>(item, out var edible)
               && edible.Edible == IngestionSystem.Drink
               && _solution.TryGetSolution(item, edible.Solution, out solution, out _);
    }

    private bool IsPartlyEaten(RestaurantPortalComponent portal, EntityUid item)
    {
        if (!TryComp<EdibleComponent>(item, out var edible)
            || MetaData(item).EntityPrototype is not { } proto
            || !_solution.TryGetSolution(proto, edible.Solution, out var fresh))
            return false;

        return _ingestion.EdibleVolume((item, edible)) < fresh.Volume * portal.MinFoodPortion;
    }

    /// <summary>
    /// The guest eats or drinks its order, leaves the money and goes.
    /// </summary>
    private void Serve(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest, EntityUid item, EntityUid? user)
    {
        var customer = Comp<RestaurantCustomerComponent>(guest);
        if (customer.Order is not { } orderId)
            return;

        var order = Proto.Index(orderId);
        var table = GetTable(guest);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(guest):entity} was served {ToPrettyString(item):entity} by {(user == null ? "someone who left it on the table" : ToPrettyString(user.Value)):player} and paid {order.Price} spesos");

        if (TryComp<EdibleComponent>(item, out var edible))
            _audio.PlayPvs(edible.UseSound ?? Proto.Index(edible.Edible).UseSound, guest);

        Consume(item, order.Reagent != null, table);

        _stack.SpawnAtPosition(order.Price, portal.Comp.Currency, table);
        _audio.PlayPvs(portal.Comp.PaySound, guest);

        portal.Comp.Served++;
        portal.Comp.Income += order.Price;
        if (_station.GetOwningStation(portal) is { } station)
            _economy.Add(station, EconomyTotal.Tourists, order.Price);

        Leave(portal, guest, served: true);
    }

    /// <summary>
    /// Where the guest leaves the money and the dirty dishes.
    /// </summary>
    private EntityCoordinates GetTable(Entity<RestaurantVisitComponent> guest)
    {
        if (TryComp<RestaurantSeatComponent>(guest.Comp.Seat, out var seat)
            && Transform(guest.Comp.Seat.Value).GridUid is { } grid
            && TryComp<MapGridComponent>(grid, out var gridComp))
            return _map.GridTileToLocal(grid, gridComp, seat.TableTile);

        return Transform(guest).Coordinates;
    }

    private void Consume(EntityUid item, bool drink, EntityCoordinates table)
    {
        // A drink leaves its glass behind.
        if (drink && TryGetDrink(item, out var solution))
        {
            _solution.RemoveAllSolution(solution.Value);
            return;
        }

        // Whatever someone hid inside is not a part of the dish.
        if (TryComp<ContainerManagerComponent>(item, out var containers))
        {
            foreach (var container in _container.GetAllContainers(item, containers))
            {
                foreach (var hidden in container.ContainedEntities.ToArray())
                {
                    if (!HasComp<SolutionComponent>(hidden))
                        _container.Remove(hidden, container, force: true, destination: table);
                }
            }
        }

        if (TryComp<EdibleComponent>(item, out var edible))
            _ingestion.SpawnTrash((item, edible));

        QueueDel(item);
    }
}
