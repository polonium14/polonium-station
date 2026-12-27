using Content.Server.Administration.Logs;
using Content.Server.Destructible;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityTable;
using Content.Shared.GameTicking;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Stacks;
using Content.Shared.Station.Systems;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Exodrone;

/// <summary>
/// Exploration drones: scanner dishes find sites, drones fly there, go through encounters and text adventures, and bring back loot.
/// Drones that are away wait on a paused map.
/// </summary>
/// <remarks>
/// Ported from AquilaStation, which took it from /tg/station (tgstation/tgstation#57851 by AnturK) and extended it.
/// </remarks>
public sealed partial class ExodroneSystem : EntitySystem
{
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityTableSystem _tables = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private TimeSpan _nextUpdate;

    /// <summary>
    /// Changes whenever something that the consoles show changes.
    /// </summary>
    private int _revision;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        InitializeDrones();
        InitializeScanners();
        InitializeConsoles();
        InitializeTrade();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        // Drones that are away are paused.
        var drones = AllEntityQuery<ExodroneComponent>();
        while (drones.MoveNext(out var uid, out var drone))
        {
            if (drone.Status is ExodroneStatus.Travel or ExodroneStatus.Busy && now >= drone.BusyEnd)
                FinishWork((uid, drone));
        }

        if (GetSector() is { Comp.Scan: { } scan } sector && now >= scan.End)
            FinishScan(sector, scan);

        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;
        UpdateScanPower();
        UpdateConsoles();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _nameCounts.Clear();
        _nextUpdate = TimeSpan.Zero;
    }

    private Entity<ExodroneSectorComponent>? GetSector()
    {
        var query = AllEntityQuery<ExodroneSectorComponent>();
        return query.MoveNext(out var uid, out var comp) ? (uid, comp) : null;
    }

    private Entity<ExodroneSectorComponent> EnsureSector()
    {
        if (GetSector() is { } sector)
            return sector;

        var uid = Spawn("ExodroneSector", MapCoordinates.Nullspace);
        return (uid, Comp<ExodroneSectorComponent>(uid));
    }
}
