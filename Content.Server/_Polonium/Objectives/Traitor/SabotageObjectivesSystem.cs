using Content.Server._EE.Supermatter.Systems;
using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Construction.Components;
using Content.Server.Objectives.Systems;
using Content.Server.PowerSink;
using Content.Shared._EE.Supermatter.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Localizations;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Pinpointer;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Silicons.Laws;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Station.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Objectives about breaking the station and its machines.
/// </summary>
public sealed partial class SabotageObjectivesSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private NumberObjectiveSystem _number = default!;
    [Dependency] private ObjectiveDeviceSystem _device = default!;
    [Dependency] private ObjectiveItemSystem _objectiveItem = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;

    /// <summary>
    /// How often sinks and the supermatter are looked at.
    /// </summary>
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Counting the whole station is slow, so its result is reused for this long.
    /// </summary>
    private static readonly TimeSpan StationCheckInterval = TimeSpan.FromSeconds(30);

    private const float JoulesPerMegajoule = 1_000_000f;

    // partial pressures a human can stand
    private const float MinOxygen = 16f;
    private const float MaxPlasma = 0.5f;
    private const float MaxCarbonDioxide = 8f;

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PowerDrainConditionComponent, ObjectiveGetProgressEvent>(OnPowerDrainProgress);

        SubscribeLocalEvent<SupermatterDamageConditionComponent, ObjectiveAssignedEvent>(OnSupermatterAssigned);
        SubscribeLocalEvent<SupermatterDamageConditionComponent, ObjectiveGetProgressEvent>(OnSupermatterProgress);

        SubscribeLocalEvent<DestroyMachinesConditionComponent, ObjectiveAssignedEvent>(OnMachinesAssigned);
        SubscribeLocalEvent<DestroyMachinesConditionComponent, ObjectiveAfterAssignEvent>(OnMachinesAfterAssign);
        SubscribeLocalEvent<DestroyMachinesConditionComponent, ObjectiveGetProgressEvent>(OnMachinesProgress);

        SubscribeLocalEvent<StationIntegrityConditionComponent, ObjectiveAssignedEvent>(OnIntegrityAssigned);
        SubscribeLocalEvent<StationIntegrityConditionComponent, ObjectiveGetProgressEvent>(OnIntegrityProgress);

        SubscribeLocalEvent<AirSabotageConditionComponent, ObjectiveAssignedEvent>(OnAirAssigned);
        SubscribeLocalEvent<AirSabotageConditionComponent, ObjectiveAfterAssignEvent>(OnAirAfterAssign);
        SubscribeLocalEvent<AirSabotageConditionComponent, ObjectiveGetProgressEvent>(OnAirProgress);

        SubscribeLocalEvent<HackedLawConditionComponent, ObjectiveGetProgressEvent>(OnHackedLawProgress);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var sinks = EntityQueryEnumerator<PowerSinkComponent, ObjectiveItemComponent, BatteryComponent>();
        while (sinks.MoveNext(out var uid, out _, out _, out _))
        {
            if (_objectiveItem.TryGetObjective<PowerDrainConditionComponent>(uid, out var objective))
                objective.Value.Comp.Drained = Math.Max(objective.Value.Comp.Drained, _battery.GetCharge(uid).Charge);
        }

        var crystals = EntityQueryEnumerator<SupermatterDamageConditionComponent>();
        while (crystals.MoveNext(out var comp))
        {
            if (TryComp<SupermatterComponent>(comp.Crystal, out var crystal))
                comp.Lowest = Math.Min(comp.Lowest, SupermatterSystem.GetIntegrity(crystal));
        }
    }

    private void OnPowerDrainProgress(Entity<PowerDrainConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var target = Math.Max(1, _number.GetTarget(ent)) * JoulesPerMegajoule;
        args.Progress = Math.Clamp(ent.Comp.Drained / target, 0f, 1f);
    }

    #region Supermatter

    private void OnSupermatterAssigned(Entity<SupermatterDamageConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        var query = EntityQueryEnumerator<SupermatterComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (_station.GetOwningStation(uid) == null)
                continue;

            ent.Comp.Crystal = uid;
            return;
        }

        args.Cancelled = true;
    }

    private void OnSupermatterProgress(Entity<SupermatterDamageConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        // gone means it delaminated
        if (TerminatingOrDeleted(ent.Comp.Crystal))
        {
            args.Progress = 0f;
            return;
        }

        args.Progress = ent.Comp.Lowest < ent.Comp.Threshold
            ? 1f
            : Math.Clamp((100f - ent.Comp.Lowest) / (100f - ent.Comp.Threshold), 0f, 0.99f);
    }

    #endregion

    #region Machines

    private void OnMachinesAssigned(Entity<DestroyMachinesConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        var machines = new List<MachineTarget>(ent.Comp.Machines);
        _random.Shuffle(machines);
        foreach (var machine in machines)
        {
            var found = GetMachines(machine, anchoredOnly: true);
            if (found.Count == 0)
                continue;

            _random.Shuffle(found);
            foreach (var coords in found)
            {
                if (ent.Comp.Places.Count >= ent.Comp.MaxPlaces)
                    break;

                if (!IsNearAny(coords, ent.Comp.Places, ent.Comp.Range))
                    ent.Comp.Places.Add(coords);
            }

            ent.Comp.Machine = machine;
            return;
        }

        args.Cancelled = true;
    }

    private void OnMachinesAfterAssign(Entity<DestroyMachinesConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (ent.Comp.Machine is not { } machine)
            return;

        var names = new List<string>();
        foreach (var place in ent.Comp.Places)
        {
            var name = _navMap.GetNearestBeaconString(_transform.ToMapCoordinates(place), onlyName: true);
            if (!names.Contains(name))
                names.Add(name);
        }

        _metaData.SetEntityName(ent,
            Loc.GetString(ent.Comp.Title,
                ("machine", Loc.GetString(machine.Name)),
                ("places", ContentLocalizationManager.FormatList(names))),
            args.Meta);
    }

    private void OnMachinesProgress(Entity<DestroyMachinesConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 0f;
        if (ent.Comp.Machine is not { } machine || ent.Comp.Places.Count == 0)
            return;

        // unwrenching a machine doesn't destroy it
        var remaining = GetMachines(machine, anchoredOnly: false);
        var cleared = 0;
        foreach (var place in ent.Comp.Places)
        {
            if (!IsNearAny(place, remaining, ent.Comp.Range))
                cleared++;
        }

        args.Progress = cleared / (float) ent.Comp.Places.Count;
    }

    private List<EntityCoordinates> GetMachines(MachineTarget machine, bool anchoredOnly)
    {
        var found = new List<EntityCoordinates>();
        var type = Factory.GetRegistration(machine.Component).Type;
        var query = EntityManager.AllEntityQueryEnumerator(type);
        while (query.MoveNext(out var uid, out _))
        {
            var xform = Transform(uid);
            if (anchoredOnly && !xform.Anchored || _station.GetOwningStation(uid, xform) == null)
                continue;

            if (machine.Prototypes.Count == 0 || Prototype(uid) is { } proto && machine.Prototypes.Contains(proto.ID))
                found.Add(xform.Coordinates);
        }

        return found;
    }

    private bool IsNearAny(EntityCoordinates coords, List<EntityCoordinates> others, float range)
    {
        foreach (var other in others)
        {
            if (_transform.InRange(coords, other, range))
                return true;
        }

        return false;
    }

    #endregion

    #region Station

    private void OnIntegrityAssigned(Entity<StationIntegrityConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        ent.Comp.Grid = _device.GetStationGrid(args.Mind);
        ent.Comp.Baseline = CountStationParts(ent.Comp.Grid);
        ent.Comp.NextCheck = _timing.CurTime + StationCheckInterval;
        if (ent.Comp.Baseline == 0)
            args.Cancelled = true;
    }

    private void OnIntegrityProgress(Entity<StationIntegrityConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (_timing.CurTime >= ent.Comp.NextCheck)
        {
            ent.Comp.NextCheck = _timing.CurTime + StationCheckInterval;
            ent.Comp.Integrity = Math.Min(100f, 100f * CountStationParts(ent.Comp.Grid) / Math.Max(1, ent.Comp.Baseline));
        }

        args.Progress = ent.Comp.Integrity < ent.Comp.Threshold
            ? 1f
            : Math.Clamp((100f - ent.Comp.Integrity) / (100f - ent.Comp.Threshold), 0f, 0.99f);
    }

    /// <summary>
    /// Counts tiles, walls, windows, doors and machines of a grid.
    /// </summary>
    private int CountStationParts(EntityUid? grid)
    {
        if (!TryComp<MapGridComponent>(grid, out var gridComp))
            return 0;

        var count = 0;
        foreach (var _ in _map.GetAllTiles(grid.Value, gridComp))
        {
            count++;
        }

        var airtight = EntityQueryEnumerator<AirtightComponent, TransformComponent>();
        while (airtight.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid == grid && xform.Anchored)
                count++;
        }

        var machines = EntityQueryEnumerator<MachineComponent, TransformComponent>();
        while (machines.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid == grid && xform.Anchored)
                count++;
        }

        return count;
    }

    private void OnAirAssigned(Entity<AirSabotageConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        ent.Comp.Grid = _device.GetStationGrid(args.Mind);
        ent.Comp.Tiles = GetBreathableTiles(ent.Comp.Grid);
        if (ent.Comp.Tiles.Count == 0)
        {
            args.Cancelled = true;
            return;
        }

        ent.Comp.Target = _random.Pick(ent.Comp.Percents);
        ent.Comp.NextCheck = _timing.CurTime + StationCheckInterval;
    }

    private void OnAirAfterAssign(Entity<AirSabotageConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Title, ("percent", ent.Comp.Target)), args.Meta);
    }

    private void OnAirProgress(Entity<AirSabotageConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (_timing.CurTime >= ent.Comp.NextCheck)
        {
            ent.Comp.NextCheck = _timing.CurTime + StationCheckInterval;
            ent.Comp.Unbreathable = 100f * CountUnbreathableTiles(ent.Comp) / Math.Max(1, ent.Comp.Tiles.Count);
        }

        args.Progress = Math.Clamp(ent.Comp.Unbreathable / Math.Max(1, ent.Comp.Target), 0f, 1f);
    }

    private HashSet<Vector2i> GetBreathableTiles(EntityUid? grid)
    {
        var tiles = new HashSet<Vector2i>();
        if (!TryComp<MapGridComponent>(grid, out var gridComp))
            return tiles;

        foreach (var tile in _map.GetAllTiles(grid.Value, gridComp))
        {
            if (IsBreathable(grid.Value, tile.GridIndices))
                tiles.Add(tile.GridIndices);
        }

        return tiles;
    }

    /// <summary>
    /// Only looks at the tiles that were breathable at the start, so air in new or repaired rooms doesn't make up for them.
    /// </summary>
    private int CountUnbreathableTiles(AirSabotageConditionComponent comp)
    {
        // the whole station is gone
        if (comp.Grid is not { } grid || TerminatingOrDeleted(grid))
            return comp.Tiles.Count;

        var count = 0;
        foreach (var tile in comp.Tiles)
        {
            if (!IsBreathable(grid, tile))
                count++;
        }

        return count;
    }

    private bool IsBreathable(EntityUid grid, Vector2i tile)
    {
        // walls have no air
        return _atmosphere.GetTileMixture(grid, null, tile) is { } air && IsBreathable(air);
    }

    private bool IsBreathable(GasMixture air)
    {
        if (!_atmosphere.IsMixtureProbablySafe(air) || air.TotalMoles <= 0f)
            return false;

        var pressurePerMole = air.Pressure / air.TotalMoles;
        return air.GetMoles(Gas.Oxygen) * pressurePerMole >= MinOxygen
               && air.GetMoles(Gas.Plasma) * pressurePerMole <= MaxPlasma
               && air.GetMoles(Gas.CarbonDioxide) * pressurePerMole <= MaxCarbonDioxide;
    }

    #endregion

    private void OnHackedLawProgress(Entity<HackedLawConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 0f;
        if (!ProtoMan.Index(ent.Comp.LawBoard).TryComp<SiliconLawProviderComponent>(out var board, Factory)
            || !ProtoMan.TryIndex(board.Laws, out var lawset))
            return;

        var query = EntityQueryEnumerator<StationAiHeldComponent, SiliconLawProviderComponent>();
        while (query.MoveNext(out var uid, out _, out var provider))
        {
            if (provider.Lawset == null || !_mind.TryGetMind(uid, out _, out _))
                continue;

            foreach (var law in provider.Lawset.Laws)
            {
                foreach (var hacked in lawset.Laws)
                {
                    if (law.LawString != ProtoMan.Index<SiliconLawPrototype>(hacked).LawString)
                        continue;

                    args.Progress = 1f;
                    return;
                }
            }
        }
    }
}
