using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Events;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Database;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Remote control of the infiltrator cruiser.
/// </summary>
public sealed partial class InfiltratorShuttleSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private InfiltratorRuleSystem _rule = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;

    private const int ArrivalAttempts = 32;

    private List<Entity<MapGridComponent>> _grids = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorShuttleComponent, ConsoleFTLAttemptEvent>(OnFTLAttempt);
    }

    private void OnFTLAttempt(Entity<InfiltratorShuttleComponent> ent, ref ConsoleFTLAttemptEvent args)
    {
        var query = EntityQueryEnumerator<InfiltratorRuleComponent>();
        while (query.MoveNext(out _, out var rule))
        {
            if (rule.Shuttle != ent.Owner || !rule.Finished)
                continue;

            args.Cancelled = true;
            args.Reason = Loc.GetString("infiltrator-shuttle-locked");
            return;
        }
    }

    /// <summary>
    /// Whether the cruiser waits in the base and can be called to the station.
    /// </summary>
    public bool CanCall(Entity<InfiltratorRuleComponent> rule)
    {
        return IsReady(rule, out var atBase) && atBase;
    }

    /// <summary>
    /// Whether the cruiser is away and can be sent back to the base.
    /// </summary>
    public bool CanReturn(Entity<InfiltratorRuleComponent> rule)
    {
        return IsReady(rule, out var atBase) && !atBase && Exists(rule.Comp.BaseGrid);
    }

    private bool IsReady(Entity<InfiltratorRuleComponent> rule, out bool atBase)
    {
        atBase = false;
        if (rule.Comp.Finished
            || rule.Comp.Shuttle is not { } shuttle
            || TerminatingOrDeleted(shuttle)
            || !HasComp<ShuttleComponent>(shuttle)
            || HasComp<FTLComponent>(shuttle))
        {
            return false;
        }

        atBase = Transform(shuttle).MapUid == rule.Comp.BaseMap;
        return true;
    }

    /// <summary>
    /// Sends the cruiser from the base to a random place next to the station.
    /// </summary>
    public bool TryCall(Entity<InfiltratorRuleComponent> rule, EntityUid user)
    {
        if (!CanCall(rule) || !CheckFTL(rule, user))
            return false;

        if (!TryFindArrival(rule, out var arrival, out var station))
        {
            _popup.PopupEntity(Loc.GetString("infiltrator-shuttle-no-place"), user, user);
            return false;
        }

        var shuttle = rule.Comp.Shuttle!.Value;
        _shuttle.FTLToCoordinates(shuttle, Comp<ShuttleComponent>(shuttle), arrival, Angle.Zero);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} remotely called {ToPrettyString(shuttle):shuttle} to the station");
        _rule.Announce(rule, Loc.GetString("infiltrator-shuttle-called", ("name", Name(user)), ("station", Name(station))));
        return true;
    }

    /// <summary>
    /// Sends the cruiser back to the base.
    /// </summary>
    public bool TryReturn(Entity<InfiltratorRuleComponent> rule, EntityUid user)
    {
        if (!CanReturn(rule) || !CheckFTL(rule, user))
            return false;

        var shuttle = rule.Comp.Shuttle!.Value;
        _shuttle.FTLToDock(shuttle, Comp<ShuttleComponent>(shuttle), rule.Comp.BaseGrid!.Value);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} remotely sent {ToPrettyString(shuttle):shuttle} to the base");
        _rule.Announce(rule, Loc.GetString("infiltrator-shuttle-returned", ("name", Name(user))));
        return true;
    }

    private bool CheckFTL(Entity<InfiltratorRuleComponent> rule, EntityUid user)
    {
        if (_shuttle.CanFTL(rule.Comp.Shuttle!.Value, out var reason))
            return true;

        _popup.PopupEntity(reason, user, user);
        return false;
    }

    private bool TryFindArrival(Entity<InfiltratorRuleComponent> rule, out EntityCoordinates arrival, out EntityUid station)
    {
        arrival = default;
        station = default;

        // Central Command is a station too, but there is nothing to do there.
        if (!_station.TryGetRandomStation<StationEventEligibleComponent>(out var picked))
            return false;

        station = picked.Value.Owner;
        if (_station.GetLargestGrid(station) is not { } grid
            || !TryComp<MapGridComponent>(rule.Comp.Shuttle, out var shuttleGrid))
        {
            return false;
        }

        var xform = Transform(grid);
        if (xform.MapUid is not { } map)
            return false;

        var stationBox = _physics.GetWorldAABB(grid);
        var shuttleRadius = shuttleGrid.LocalAABB.Size.Length() / 2f;
        for (var i = 0; i < ArrivalAttempts; i++)
        {
            var distance = stationBox.Size.Length() / 2f
                + shuttleRadius
                + _random.NextFloat(rule.Comp.MinArrivalDistance, rule.Comp.MaxArrivalDistance);
            var center = stationBox.Center + _random.NextAngle().ToVec() * distance;

            // Arriving on top of another grid would crush whoever is there. The ground of a planet is not an obstacle.
            _grids.Clear();
            _map.FindGridsIntersecting(xform.MapID, Box2.CenteredAround(center, new Vector2(shuttleRadius * 2f, shuttleRadius * 2f)), ref _grids, includeMap: false);
            if (_grids.Count != 0)
                continue;

            arrival = new EntityCoordinates(map, center - shuttleGrid.LocalAABB.Center);
            return true;
        }

        return false;
    }
}
