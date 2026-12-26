using System.Diagnostics.CodeAnalysis;
using Content.Server.NPC.HTN;
using Content.Shared._Polonium.Restaurant;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.Random.Helpers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Restaurant;

public sealed partial class RestaurantSystem
{
    /// <summary>
    /// Blackboard key with the place the guest walks to.
    /// </summary>
    private const string WalkTargetKey = "RestaurantWalkTarget";

    /// <summary>
    /// How close to its seat a guest has to be to sit down.
    /// </summary>
    private const float SeatDistance = 0.7f;

    /// <summary>
    /// How close to the portal a guest has to be to go through it.
    /// </summary>
    private const float PortalDistance = 1f;

    /// <summary>
    /// The guest gives up a fight when its target runs this far.
    /// </summary>
    private const float FightDistance = 9f;

    /// <summary>
    /// How many times someone may bother the guests before they fight back.
    /// </summary>
    private const int MaxWarnings = 2;

    private static readonly TimeSpan SeatSearchDelay = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan SeatWalkTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LeaveWalkTime = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan MinComplaintDelay = TimeSpan.FromSeconds(80);
    private static readonly TimeSpan MaxComplaintDelay = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan WarningDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FightTime = TimeSpan.FromSeconds(30);

    private void InitializeCustomers()
    {
        SubscribeLocalEvent<RestaurantVisitComponent, ComponentShutdown>(OnVisitShutdown);
        SubscribeLocalEvent<RestaurantVisitComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<RestaurantVisitComponent, DamageDealtEvent>(OnDamaged);
        SubscribeLocalEvent<RestaurantVisitComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<RestaurantVisitComponent, ExaminedEvent>(OnExamined);
    }

    #region Arriving and leaving

    private void SpawnGuest(Entity<RestaurantPortalComponent> portal, RestaurantVenuePrototype venue)
    {
        var weights = new Dictionary<ProtoId<RestaurantCustomerPrototype>, float>();
        foreach (var (id, weight) in venue.Customers)
        {
            if (CanVisit(portal, Proto.Index(id)))
                weights.Add(id, weight);
        }

        if (weights.Count == 0)
            return;

        SpawnGuest(portal, _random.Pick(weights));
    }

    /// <summary>
    /// Brings a guest of the given kind through the portal.
    /// </summary>
    public EntityUid SpawnGuest(Entity<RestaurantPortalComponent> portal, ProtoId<RestaurantCustomerPrototype> kindId)
    {
        var kind = Proto.Index(kindId);
        if (kind.Unique)
            portal.Comp.UniqueSeen.Add(kindId);

        var guest = SpawnAtPosition(kind.Entity, Transform(portal).Coordinates);
        _metaData.SetEntityName(guest, Loc.GetString("restaurant-guest-name", ("prefix", _random.Pick(Proto.Index(kind.Names)))));

        var visit = EnsureComp<RestaurantVisitComponent>(guest);
        visit.Portal = portal;
        visit.Kind = kindId;
        visit.PatienceEnd = _timing.CurTime + kind.Patience;

        var customer = EnsureComp<RestaurantCustomerComponent>(guest);
        customer.Portal = portal;
        Dirty(guest, customer);

        portal.Comp.Guests.Add(guest);
        _audio.PlayPvs(portal.Comp.ArriveSound, portal);
        return guest;
    }

    private bool CanVisit(Entity<RestaurantPortalComponent> portal, RestaurantCustomerPrototype kind)
    {
        if (kind.Unique && portal.Comp.UniqueSeen.Contains(kind.ID))
            return false;

        if (!kind.Orders.TryGetValue(portal.Comp.Venue, out var orders))
            return false;

        foreach (var order in orders.Keys)
        {
            if (Proto.Index(order).OpenerSlots is not { } slots || PickOpenerClothing(portal, slots) != null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Sends the guest back to the portal.
    /// </summary>
    private void Leave(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest, bool served)
    {
        StopFight(guest);
        ReleaseSeat(guest);
        ClearOrder(guest);
        _buckle.TryUnbuckle(guest.Owner, null, popup: false);

        guest.Comp.Status = RestaurantCustomerStatus.Leaving;
        guest.Comp.WalkEnd = _timing.CurTime + LeaveWalkTime;
        SetWalkTarget(guest, Transform(portal).Coordinates);
        _appearance.SetData(guest, RestaurantCustomerVisuals.Leaving, true);

        if (!served)
            portal.Comp.Lost++;

        var kind = Proto.Index(guest.Comp.Kind);
        Say(guest, served ? kind.HappyLines : kind.MadLines);
    }

    private void Vanish(Entity<RestaurantPortalComponent> portal, EntityUid guest)
    {
        _audio.PlayPvs(portal.Comp.LeaveSound, Transform(guest).Coordinates);
        QueueDel(guest);
    }

    private void OnVisitShutdown(Entity<RestaurantVisitComponent> ent, ref ComponentShutdown args)
    {
        ReleaseSeat(ent);

        if (!TryComp<RestaurantPortalComponent>(ent.Comp.Portal, out var portal))
            return;

        // A guest destroyed or taken away before it left is a lost one.
        if (portal.Guests.Remove(ent) && ent.Comp.Status != RestaurantCustomerStatus.Leaving)
            portal.Lost++;
    }

    private void OnMindAdded(Entity<RestaurantVisitComponent> ent, ref MindAddedMessage args)
    {
        // A player took the robot over, so the venue must not order it around or delete it anymore.
        StopFight(ent);
        ClearOrder(ent);
        RemCompDeferred<RestaurantCustomerComponent>(ent);
        RemCompDeferred<RestaurantVisitComponent>(ent);
    }

    #endregion

    #region Waiting

    private void UpdateGuest(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest)
    {
        var now = _timing.CurTime;

        if (guest.Comp.Status == RestaurantCustomerStatus.Leaving)
        {
            if (now >= guest.Comp.WalkEnd || GetGridDistance(guest, portal) <= PortalDistance)
                Vanish(portal, guest);

            return;
        }

        if (now >= guest.Comp.PatienceEnd)
        {
            Leave(portal, guest, served: false);
            return;
        }

        if (guest.Comp.FightTarget is { } target)
        {
            if (now < guest.Comp.FightEnd && _mobState.IsAlive(target) && GetGridDistance(guest, target) <= FightDistance)
                return;

            StopFight(guest);
        }

        // Whoever pulls the guest decides where it goes. The walk starts over when they let go.
        if (TryComp<PullableComponent>(guest, out var pullable) && pullable.BeingPulled)
        {
            guest.Comp.WalkEnd = now + SeatWalkTime;
            SetWalkTarget(guest, null);
            return;
        }

        switch (guest.Comp.Status)
        {
            case RestaurantCustomerStatus.WaitingForSeat:
                if (now >= guest.Comp.NextSeatSearch)
                    FindSeat(portal, guest);
                break;

            case RestaurantCustomerStatus.GoingToSeat:
                WalkToSeat(portal, guest);
                break;

            case RestaurantCustomerStatus.WaitingForOrder:
                WaitForOrder(portal, guest);
                break;
        }
    }

    private void FindSeat(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest)
    {
        guest.Comp.NextSeatSearch = _timing.CurTime + SeatSearchDelay;

        if (!TryPickSeat(portal, guest, out var seat))
        {
            if (_timing.CurTime >= portal.Comp.NextArrange)
                ArrangeSeats(portal);

            if (!TryPickSeat(portal, guest, out seat))
            {
                // Something may have been in the way only for a moment.
                guest.Comp.BadSeats.Clear();

                if (_timing.CurTime >= guest.Comp.NextComplaint)
                {
                    DelayComplaint(guest);
                    Say(guest, Proto.Index(guest.Comp.Kind).NoSeatLines);
                }

                return;
            }
        }

        seat.Value.Comp.Guest = guest;
        guest.Comp.Seat = seat;
        guest.Comp.Status = RestaurantCustomerStatus.GoingToSeat;
        guest.Comp.WalkEnd = _timing.CurTime + SeatWalkTime;
        SetWalkTarget(guest, Transform(seat.Value).Coordinates);
    }

    private bool TryPickSeat(Entity<RestaurantPortalComponent> portal,
        Entity<RestaurantVisitComponent> guest,
        [NotNullWhen(true)] out Entity<RestaurantSeatComponent>? seat)
    {
        var free = new List<Entity<RestaurantSeatComponent>>();
        foreach (var uid in portal.Comp.Seats)
        {
            if (TryComp<RestaurantSeatComponent>(uid, out var comp)
                && comp.Guest == null
                && !guest.Comp.BadSeats.Contains(uid)
                && IsSeatUsable((uid, comp)))
                free.Add((uid, comp));
        }

        seat = free.Count > 0 ? _random.Pick(free) : null;
        return seat != null;
    }

    private void WalkToSeat(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest)
    {
        if (!TryComp<RestaurantSeatComponent>(guest.Comp.Seat, out var seat))
        {
            LoseSeat(guest);
            return;
        }

        var seatUid = guest.Comp.Seat.Value;
        if (GetGridDistance(guest, seatUid) is not { } distance || distance > SeatDistance)
        {
            if (_timing.CurTime < guest.Comp.WalkEnd && IsSeatUsable((seatUid, seat)))
            {
                SetWalkTarget(guest, Transform(seatUid).Coordinates);
                return;
            }

            guest.Comp.BadSeats.Add(seatUid);
            LoseSeat(guest);
            return;
        }

        SetWalkTarget(guest, null);

        // No user: the robots have no hands to buckle themselves with.
        if (seat.Chair is { } chair && !_buckle.TryBuckle(guest, null, chair, popup: false))
        {
            guest.Comp.BadSeats.Add(seatUid);
            LoseSeat(guest);
            return;
        }

        if (seat.Chair == null)
            FaceTable(guest, (seatUid, seat));

        guest.Comp.Status = RestaurantCustomerStatus.WaitingForOrder;

        // A guest put back on a seat still wants the same thing.
        if (Comp<RestaurantCustomerComponent>(guest).Order == null)
            PlaceOrder(portal, guest);
    }

    private void WaitForOrder(Entity<RestaurantPortalComponent> portal, Entity<RestaurantVisitComponent> guest)
    {
        if (!TryComp<RestaurantSeatComponent>(guest.Comp.Seat, out var seat)
            || seat.HasTable && !IsTableInFront((guest.Comp.Seat.Value, seat)))
        {
            LoseSeat(guest);
            return;
        }

        // Someone unbuckled, pushed or dragged the guest away.
        var sitting = seat.Chair == null || TryComp<BuckleComponent>(guest, out var buckle) && buckle.BuckledTo == seat.Chair;
        if (!sitting || GetGridDistance(guest, guest.Comp.Seat.Value) is not { } distance || distance > SeatDistance)
        {
            guest.Comp.Status = RestaurantCustomerStatus.GoingToSeat;
            guest.Comp.WalkEnd = _timing.CurTime + SeatWalkTime;
            return;
        }

        if (CheckTable(portal, guest, (guest.Comp.Seat.Value, seat)))
            return;

        if (_timing.CurTime < guest.Comp.NextComplaint)
            return;

        DelayComplaint(guest);
        Say(guest, Proto.Index(guest.Comp.Kind).WaitingLines);
    }

    private bool IsTableInFront(Entity<RestaurantSeatComponent> seat)
    {
        return Transform(seat).GridUid is { } grid
               && TryComp<MapGridComponent>(grid, out var gridComp)
               && IsTable((grid, gridComp), seat.Comp.TableTile);
    }

    private void FaceTable(EntityUid guest, Entity<RestaurantSeatComponent> seat)
    {
        if (Transform(seat).GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
            return;

        var tile = _map.TileIndicesFor(grid, gridComp, Transform(seat).Coordinates);
        _transform.SetLocalRotation(guest, new Angle((System.Numerics.Vector2) (seat.Comp.TableTile - tile)) + Angle.FromDegrees(90));
    }

    private void DelayComplaint(Entity<RestaurantVisitComponent> guest)
    {
        guest.Comp.NextComplaint = _timing.CurTime + _random.Next(MinComplaintDelay, MaxComplaintDelay);
    }

    /// <summary>
    /// Has the guest look for another seat.
    /// </summary>
    private void LoseSeat(Entity<RestaurantVisitComponent> guest)
    {
        ReleaseSeat(guest);
        _buckle.TryUnbuckle(guest.Owner, null, popup: false);
        SetWalkTarget(guest, null);
        guest.Comp.Status = RestaurantCustomerStatus.WaitingForSeat;
        guest.Comp.NextSeatSearch = _timing.CurTime;
    }

    private void ReleaseSeat(Entity<RestaurantVisitComponent> guest)
    {
        if (TryComp<RestaurantSeatComponent>(guest.Comp.Seat, out var seat) && seat.Guest == guest.Owner)
            seat.Guest = null;

        guest.Comp.Seat = null;
    }

    /// <summary>
    /// Tells the guest's AI where to walk, or to stay where it is.
    /// </summary>
    private void SetWalkTarget(EntityUid guest, EntityCoordinates? target)
    {
        if (!TryComp<HTNComponent>(guest, out var htn))
            return;

        var walking = htn.Blackboard.TryGetValue<EntityCoordinates>(WalkTargetKey, out var current, EntityManager);
        if (target == null ? !walking : walking && current == target)
            return;

        if (target is { } coordinates)
            _npc.SetBlackboard(guest, WalkTargetKey, coordinates, htn);
        else
            htn.Blackboard.Remove<EntityCoordinates>(WalkTargetKey);

        Rethink(htn);
    }

    /// <summary>
    /// Drops what the guest's AI is doing, because it no longer makes sense.
    /// </summary>
    private void Rethink(HTNComponent htn)
    {
        if (htn.Plan is { } plan)
        {
            _htn.ShutdownTask(plan.CurrentOperator, htn.Blackboard, HTNOperatorStatus.Failed);
            _htn.ShutdownPlan(htn);
        }

        _htn.Replan(htn);
    }

    private static RestaurantCustomerStatus GetStatus(RestaurantVisitComponent visit)
    {
        return visit.FightTarget != null ? RestaurantCustomerStatus.Fighting : visit.Status;
    }

    private float GetPatience(RestaurantVisitComponent visit)
    {
        var left = (visit.PatienceEnd - _timing.CurTime) / Proto.Index(visit.Kind).Patience;
        return visit.Status == RestaurantCustomerStatus.Leaving ? 0f : Math.Clamp((float) left, 0f, 1f);
    }

    private void OnExamined(Entity<RestaurantVisitComponent> ent, ref ExaminedEvent args)
    {
        if (!TryComp<RestaurantCustomerComponent>(ent, out var customer) || customer.Order is not { } order)
            return;

        args.PushMarkup(Loc.GetString("restaurant-guest-examine-order", ("order", GetOrderName(order, customer.OrderItem))));
        args.PushMarkup(Loc.GetString(GetPatience(ent.Comp) switch
        {
            > 0.66f => "restaurant-guest-examine-patient",
            > 0.33f => "restaurant-guest-examine-impatient",
            _ => "restaurant-guest-examine-angry",
        }));
    }

    #endregion

    #region Troublemakers

    protected override void OnPulled(Entity<RestaurantCustomerComponent> ent, EntityUid puller, bool friendly)
    {
        if (!TryComp<RestaurantVisitComponent>(ent, out var visit))
            return;

        if (friendly)
            Say(ent, Loc.GetString(Proto.Index(visit.Kind).FriendlyPullLine));
        else
            Warn((ent, visit), puller);
    }

    private void OnDamaged(Entity<RestaurantVisitComponent> ent, ref DamageDealtEvent args)
    {
        if (args.AnyPositive && args.Origin is { } origin)
            Warn(ent, origin);
    }

    private void Warn(Entity<RestaurantVisitComponent> guest, EntityUid offender)
    {
        // Other guests hit each other by accident, and turrets don't listen.
        if (offender == guest.Owner
            || guest.Comp.FightTarget == offender
            || _timing.CurTime < guest.Comp.NextWarning
            || HasComp<RestaurantVisitComponent>(offender)
            || !HasComp<MobStateComponent>(offender)
            || !_mobState.IsAlive(guest)
            || !TryComp<RestaurantPortalComponent>(guest.Comp.Portal, out var portal))
            return;

        guest.Comp.NextWarning = _timing.CurTime + WarningDelay;

        var kind = Proto.Index(guest.Comp.Kind);
        var warnings = portal.Warnings.GetValueOrDefault(offender);
        portal.Warnings[offender] = warnings + 1;

        if (warnings < MaxWarnings)
        {
            Say(guest, Loc.GetString(warnings == 0 ? kind.FirstWarningLine : kind.SecondWarningLine));
            return;
        }

        Say(guest, Loc.GetString(kind.SelfDefenseLine));
        StopFight(guest);
        _faction.AggroEntity(guest.Owner, offender);
        guest.Comp.FightTarget = offender;
        guest.Comp.FightEnd = _timing.CurTime + FightTime;
    }

    private void StopFight(Entity<RestaurantVisitComponent> guest)
    {
        if (guest.Comp.FightTarget is not { } target)
            return;

        _faction.DeAggroEntity(guest.Owner, target);
        guest.Comp.FightTarget = null;

        if (TryComp<HTNComponent>(guest, out var htn))
            Rethink(htn);
    }

    #endregion

    /// <summary>
    /// Picks something the opener wears. Things that thieves are after or that can't be taken off are left alone.
    /// </summary>
    private EntProtoId? PickOpenerClothing(Entity<RestaurantPortalComponent> portal, Dictionary<string, float> slots)
    {
        if (portal.Comp.OpenedBy is not { } opener || TerminatingOrDeleted(opener))
            return null;

        var weights = new Dictionary<EntProtoId, float>();
        foreach (var (slot, weight) in slots)
        {
            if (_inventory.TryGetSlotEntity(opener, slot, out var worn)
                && !HasComp<StealTargetComponent>(worn)
                && !HasComp<UnremoveableComponent>(worn)
                && MetaData(worn.Value).EntityPrototype is { } proto)
                weights[proto.ID] = weight;
        }

        if (weights.Count == 0)
            return null;

        return _random.Pick(weights);
    }
}
