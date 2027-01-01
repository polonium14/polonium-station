using System.Linq;
using Content.Server.Power.Components;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Database;
using Content.Shared.Physics;
using Content.Shared.Power;
using Content.Shared.Wires;
using Robust.Shared.Map.Components;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    private readonly HashSet<Entity<ApcPowerReceiverComponent>> _machines = new();

    private void InitializeScanners()
    {
        SubscribeLocalEvent<ExoscannerComponent, MapInitEvent>((uid, comp, _) => UpdateDish((uid, comp)));
        SubscribeLocalEvent<ExoscannerComponent, PowerChangedEvent>((uid, comp, _) => UpdateDish((uid, comp)));
        SubscribeLocalEvent<ExoscannerComponent, AnchorStateChangedEvent>((uid, comp, _) => UpdateDish((uid, comp)));
        SubscribeLocalEvent<ExoscannerComponent, PanelChangedEvent>((uid, comp, _) => UpdateDish((uid, comp)));
    }

    private bool IsReady(EntityUid dish)
    {
        return Transform(dish).Anchored && _power.IsPowered(dish) && !IsPanelOpen(dish);
    }

    private bool IsPanelOpen(EntityUid dish)
    {
        return TryComp<WiresPanelComponent>(dish, out var panel) && panel.Open;
    }

    private void UpdateDish(Entity<ExoscannerComponent> ent)
    {
        if (TerminatingOrDeleted(ent))
            return;

        var scanning = GetSector()?.Comp.Scan != null;
        _power.SetLoad(ent.Owner, scanning ? ent.Comp.ActiveLoad : ent.Comp.IdleLoad);

        var state = ExoscannerState.Off;
        if (IsPanelOpen(ent))
            state = ExoscannerState.Open;
        else if (IsReady(ent))
            state = scanning ? ExoscannerState.Scanning : ExoscannerState.Ready;

        _appearance.SetData(ent, ExoscannerVisuals.State, state);
    }

    private void SetScan(Entity<ExodroneSectorComponent> sector, Exoscan? scan)
    {
        sector.Comp.Scan = scan;
        _revision++;
        var query = EntityQueryEnumerator<ExoscannerComponent>();
        while (query.MoveNext(out var uid, out var dish))
        {
            UpdateDish((uid, dish));
        }
    }

    /// <summary>
    /// Finds how much every working dish gives under every condition that any of the sites has.
    /// </summary>
    private List<(float Power, Dictionary<ExoscanConditionPrototype, float> Multipliers)> GetDishes(IEnumerable<ExodroneSite> sites)
    {
        var ready = new List<Entity<ExoscannerComponent, TransformComponent>>();
        var query = EntityQueryEnumerator<ExoscannerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var dish, out var xform))
        {
            if (IsReady(uid))
                ready.Add((uid, dish, xform));
        }

        var conditions = sites.SelectMany(site => site.Conditions).ToHashSet();
        return ready.Select(dish => (dish.Comp1.Power, conditions.ToDictionary(condition => condition, condition => GetMultiplier(condition.Check, dish, ready))))
            .ToList();
    }

    private static float GetPower(List<(float Power, Dictionary<ExoscanConditionPrototype, float> Multipliers)> dishes, ExodroneSite? site)
    {
        return dishes.Sum(dish => site == null
            ? dish.Power
            : site.Conditions.Aggregate(dish.Power, (power, condition) => power * dish.Multipliers[condition]));
    }

    private float GetMultiplier(ExoscanCheck check, Entity<ExoscannerComponent, TransformComponent> dish, List<Entity<ExoscannerComponent, TransformComponent>> ready)
    {
        switch (check)
        {
            case ExoscanPowerCheck power:
                return power.Multiplier;
            case ExoscanSpacingCheck spacing:
                return ready.Any(other => other.Owner != dish.Owner && _transform.InRange(other.Comp2.Coordinates, dish.Comp2.Coordinates, spacing.Distance)) ? 0f : 1f;
            case ExoscanQuietCheck quiet:
                _machines.Clear();
                _lookup.GetEntitiesInRange(dish.Comp2.Coordinates, quiet.Range, _machines);
                return _machines.Any(machine => machine.Owner != dish.Owner && machine.Comp is { Powered: true, NeedsPower: true }) ? 0f : 1f;
            case ExoscanOffStationCheck:
                return _station.GetOwningStation(dish.Owner) == null ? 1f : 0f;
            case ExoscanWallsCheck walls:
                return CountWalls(dish.Comp2) >= walls.Walls ? 1f : 0f;
            default:
                throw new NotImplementedException($"Unknown scan check {check.GetType()}");
        }
    }

    private int CountWalls(TransformComponent dish)
    {
        if (dish.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return 0;

        var walls = 0;
        var center = _map.TileIndicesFor(gridUid, grid, dish.Coordinates);
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                if ((x, y) != (0, 0) && _turf.IsTileBlocked(gridUid, center + new Vector2i(x, y), CollisionGroup.Impassable, grid))
                    walls++;
            }
        }

        return walls;
    }

    private static TimeSpan? GetWideScanTime(ExodroneSectorComponent sector, float power)
    {
        if (sector.Band > sector.MaxBand)
            return null;

        var time = sector.WideScanTime * sector.Band * sector.Band;
        return power <= 0 || time / power > sector.MaxWideScanTime ? sector.MaxWideScanTime : time / power;
    }

    /// <summary>
    /// Time of a targeted scan, or zero if it cannot be done.
    /// </summary>
    private static TimeSpan GetTargetedScanTime(ExodroneSectorComponent sector, ExodroneSite site, ExoscanType type, float power)
    {
        if (power <= 0)
            return TimeSpan.Zero;

        return (type == ExoscanType.Deep ? sector.DeepScanTime * site.Distance : sector.PointScanTime) / power;
    }

    private void StartScan(Entity<ExoscannerConsoleComponent> console, ExoscanType type, int? siteId, EntityUid user)
    {
        var sector = EnsureSector();
        if (sector.Comp.Scan != null || !Enum.IsDefined(type))
            return;

        ExodroneSite? site = null;
        TimeSpan? time;
        float power;
        if (type == ExoscanType.Wide)
        {
            power = GetPower(GetDishes([]), null);
            time = GetWideScanTime(sector, power);
        }
        else
        {
            site = sector.Comp.Sites.FirstOrDefault(s => s.Id == siteId);
            if (site == null || (type == ExoscanType.Point ? site.PointScanned : site.DeepScanned))
                return;

            power = GetPower(GetDishes([site]), site);
            time = GetTargetedScanTime(sector, site, type, power);
        }

        if (time == null || power <= 0)
            return;

        SetScan(sector, new Exoscan(type, site, power, _timing.CurTime, _timing.CurTime + time.Value, console));
        _audio.PlayPvs(console.Comp.ScanSound, console);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):player} started a {type} scan at {ToPrettyString(console)}");
    }

    private void FinishScan(Entity<ExodroneSectorComponent> sector, Exoscan scan)
    {
        if (scan.Site is { } site)
        {
            site.Revealed = true;
            site.PointScanned |= scan.Type == ExoscanType.Point;
            site.DeepScanned |= scan.Type == ExoscanType.Deep;
        }
        else
        {
            GenerateSites(sector);
        }

        SetScan(sector, null);
    }

    /// <summary>
    /// Interrupts the scan if some of the dishes that it started with do not help anymore.
    /// </summary>
    private void UpdateScanPower()
    {
        if (GetSector() is not { Comp.Scan: { } scan } sector)
            return;

        if (GetPower(GetDishes(scan.Site == null ? [] : [scan.Site]), scan.Site) >= scan.Power)
            return;

        SetScan(sector, null);
        if (!TryComp<ExoscannerConsoleComponent>(scan.Console, out var console))
            return;

        console.Failed = true;
        _audio.PlayPvs(console.FailSound, scan.Console);
    }
}
