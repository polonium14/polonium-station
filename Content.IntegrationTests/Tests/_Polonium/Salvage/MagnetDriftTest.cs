using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Salvage;
using Content.Server.Salvage;
using Content.Server.Salvage.Magnet;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Salvage;
using Content.Shared.Alert;
using Content.Shared.Construction.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Explosion.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Salvage.Magnet;
using Content.Shared.Station;
using Content.Shared.Sticky.Components;
using Content.Shared.Trigger.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Salvage;

[TestOf(typeof(MagnetDriftSystem))]
public sealed class MagnetDriftTest : GameTest
{
    private const string Station = "MagnetDriftTestStation";
    private const string Magnet = "SalvageMagnet";
    private const string Buoy = "MooringBuoy";
    private const string Mob = "MobHuman";
    private const string Wrench = "Wrench";
    private const string Charge = "SeismicCharge";
    private const string StickyCharge = "C4";
    private const string Grenade = "ExGrenade";
    private const string EmptyCasing = "ModularGrenade";
    private const string OverloadCharge = "MooringBuoyTestOverloadCharge";
    private const string Bystander = "Table";

    private static readonly ProtoId<AlertPrototype> HoldAlert = "MagnetObjectHold";
    private static readonly ProtoId<AlertPrototype> MooredAlert = "MagnetObjectMoored";

    [TestPrototypes]
    private const string Prototypes = $@"
- type: entity
  id: {Station}
  parent: [ BaseStation, BaseStationMagnet ]
  components:
  - type: SalvageMagnetData
    activeTime: 20
  - type: SalvageMagnetDrift
    driftTime: 6
    accelerationTime: 2
    holdWarning: 3

- type: entity
  id: {OverloadCharge}
  parent: {Grenade}
  components:
  - type: Explosive
    explosionType: Default
    totalIntensity: 1000
";

    private EntityUid _station;
    private EntityUid _magnet;
    private EntityUid _stationGrid;
    private MapId _mapId;
    private Tile _floor;

    private async Task SetUpStation()
    {
        var map = await Pair.CreateTestMap();
        _mapId = map.MapId;
        _stationGrid = map.Grid;
        _floor = map.Tile.Tile;

        await Server.WaitPost(() =>
        {
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = -4; x <= 4; x++)
            for (var y = -4; y <= 4; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
            }

            var stations = SEntMan.System<ServerStationSystem>();
            _station = stations.InitializeNewStation(new StationConfig
            {
                StationPrototype = Station,
                StationComponentOverrides = new ComponentRegistry(),
            }, new[] { _stationGrid });

            _magnet = SEntMan.SpawnAtPosition(Magnet, map.GridCoords);
        });

        await RunTicksSync(5);
    }

    private SalvageMagnetDataComponent Data => SComp<SalvageMagnetDataComponent>(_station);
    private SalvageMagnetDriftComponent Drift => SComp<SalvageMagnetDriftComponent>(_station);

    /// <summary>
    /// Brings in a plain grid the way the magnet does: listed as active, held until the hold ends.
    /// </summary>
    private async Task<EntityUid> HoldTestObject(Vector2 position, int width = 7, int height = 3)
    {
        EntityUid grid = default;

        await Server.WaitPost(() =>
        {
            var maps = SEntMan.System<SharedMapSystem>();
            var created = maps.CreateGridEntity(_mapId);
            SEntMan.System<SharedTransformSystem>().SetWorldPosition(created, position);
            for (var x = 0; x < width; x++)
            for (var y = 0; y < height; y++)
            {
                maps.SetTile(created, new Vector2i(x, y), _floor);
            }

            var data = Data;
            data.ActiveEntities ??= new List<EntityUid>();
            data.ActiveEntities.Add(created);
            data.EndTime = SGameTiming.CurTime + TimeSpan.FromMinutes(10);

            var activated = new SalvageMagnetActivatedEvent { Magnet = _magnet };
            SEntMan.EventBus.RaiseEvent(EventSource.Local, ref activated);
            grid = created;
        });

        await RunTicksSync(1);
        return grid;
    }

    private async Task<EntityUid> SpawnPlayerOn(EntityUid grid, Vector2 localPosition)
    {
        EntityUid mob = default;

        await Server.WaitPost(() =>
        {
            mob = SEntMan.SpawnAtPosition(Mob, new EntityCoordinates(grid, localPosition));
            SEntMan.System<SharedGodmodeSystem>().EnableGodmode(mob);
            SEntMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, mob);
        });

        return mob;
    }

    private async Task<(EntityUid User, EntityUid Wrench)> SpawnWorker(EntityUid grid, Vector2 localPosition)
    {
        var user = await SpawnPlayerOn(grid, localPosition);
        EntityUid wrench = default;

        await Server.WaitPost(() =>
        {
            wrench = SEntMan.SpawnAtPosition(Wrench, new EntityCoordinates(grid, localPosition));
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(user, wrench), Is.True);
        });

        return (user, wrench);
    }

    private async Task<EntityUid> SpawnBuoy(EntityUid grid, Vector2 localPosition)
    {
        EntityUid buoy = default;
        await Server.WaitPost(() => buoy = SEntMan.SpawnAtPosition(Buoy, new EntityCoordinates(grid, localPosition)));
        return buoy;
    }

    private async Task ToggleAnchor(EntityUid buoy, EntityUid user, EntityUid wrench)
    {
        await Server.WaitPost(() => SEntMan.System<AnchorableSystem>().TryToggleAnchor(buoy, user, wrench));
        await RunSeconds(3);
    }

    private async Task<EntityUid> SpawnNear(string prototype, EntityUid target, Vector2 offset = default)
    {
        EntityUid spawned = default;
        await Server.WaitPost(() =>
        {
            var coords = SEntMan.GetComponent<TransformComponent>(target).Coordinates.Offset(offset);
            spawned = SEntMan.SpawnAtPosition(prototype, coords);
        });
        return spawned;
    }

    private async Task<bool> TryLoad(EntityUid buoy, EntityUid item)
    {
        var inserted = false;
        await Server.WaitPost(() =>
            inserted = SEntMan.System<ItemSlotsSystem>().TryInsert(buoy, SComp<MooringBuoyComponent>(buoy).ChargeSlot, item, null));
        await RunTicksSync(1);
        return inserted;
    }

    /// <summary>
    /// Starts the buoy's fuse and waits until it runs out.
    /// </summary>
    private async Task<bool> Detonate(EntityUid buoy, EntityUid user)
    {
        var started = false;
        var fuseTime = TimeSpan.Zero;
        await Server.WaitPost(() =>
        {
            var comp = SComp<MooringBuoyComponent>(buoy);
            fuseTime = comp.FuseTime;
            started = SEntMan.System<MagnetDriftSystem>().TryDetonate((buoy, comp), user);
        });

        if (started)
            await RunSeconds((float) fuseTime.TotalSeconds);

        await RunTicksSync(5);
        return started;
    }

    /// <summary>
    /// Wrenches a new buoy onto the object and sets off a charge in it.
    /// </summary>
    private async Task<(EntityUid Buoy, EntityUid User, EntityUid Wrench)> PinWithNewBuoy(EntityUid grid, Vector2 position)
    {
        var (user, wrench) = await SpawnWorker(grid, position - Vector2.UnitX);
        var buoy = await SpawnBuoy(grid, position);
        await ToggleAnchor(buoy, user, wrench);

        Assert.That(await TryLoad(buoy, await SpawnNear(Charge, buoy)), Is.True);
        Assert.That(await Detonate(buoy, user), Is.True);
        Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Moored));
        return (buoy, user, wrench);
    }

    /// <summary>
    /// A buoy that has never changed state has no appearance data and shows its default idle LEDs.
    /// </summary>
    private MooringBuoyState VisualsOf(EntityUid buoy)
    {
        return SEntMan.System<SharedAppearanceSystem>().TryGetData<MooringBuoyState>(buoy, MooringBuoyVisuals.State, out var state)
            ? state
            : MooringBuoyState.Idle;
    }

    private MagnetObjectState StateOf(EntityUid grid)
    {
        return SComp<MagnetObjectComponent>(grid).State;
    }

    private float DistanceFromStation(EntityUid grid)
    {
        var center = WorldBounds(grid).Center;
        return (center - WorldBounds(_stationGrid).ClosestPoint(center)).Length();
    }

    private Box2 WorldBounds(EntityUid grid)
    {
        return SEntMan.System<SharedTransformSystem>().GetWorldMatrix(grid).TransformBox(SComp<MapGridComponent>(grid).LocalAABB);
    }

    [Test]
    public async Task ReleasedObjectDriftsAwayAndIsDeletedWhenNobodyIsAboard()
    {
        await SetUpStation();

        await Server.WaitPost(() =>
            SEntMan.EventBus.RaiseLocalEvent(_magnet, new MagnetClaimOfferEvent { Index = 0 }));

        for (var i = 0; i < 30 && Data.ActiveEntities is not { Count: > 0 }; i++)
        {
            await RunSeconds(1);
        }

        EntityUid grid = default;
        Vector2 aboard = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(Data.ActiveEntities, Is.Not.Null.And.Not.Empty, "The magnet never brought anything in.");
            grid = Data.ActiveEntities!.First();
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Held));

            var maps = SEntMan.System<SharedMapSystem>();
            var gridComp = SEntMan.GetComponent<MapGridComponent>(grid);
            var tiles = maps.GetAllTiles(grid, gridComp).Select(t => t.GridIndices).ToHashSet();
            var tile = tiles.First(t =>
                tiles.Contains(t + Vector2i.Up) && tiles.Contains(t + Vector2i.Down) &&
                tiles.Contains(t + Vector2i.Left) && tiles.Contains(t + Vector2i.Right));

            foreach (var rock in maps.GetAnchoredEntities(grid, gridComp, tile).ToList())
            {
                SEntMan.DeleteEntity(rock);
            }

            aboard = tile + new Vector2(0.5f, 0.5f);
        });

        var player = await SpawnPlayerOn(grid, aboard);
        EntityUid body = default;
        await Server.WaitPost(() => body = SEntMan.SpawnAtPosition(Mob, new EntityCoordinates(grid, aboard)));
        await RunSeconds(2);

        var alerts = SEntMan.System<AlertsSystem>();
        await Server.WaitAssertion(() =>
        {
            Assert.That(alerts.IsShowingAlert(player, HoldAlert), Is.True, "Someone on a held object sees how long the hold lasts.");
            Assert.That(alerts.IsShowingAlert(player, MooredAlert), Is.False);
        });

        var holdEnd = Data.EndTime!.Value;
        var startDistance = DistanceFromStation(grid);
        await RunSeconds((float) (holdEnd - SGameTiming.CurTime).TotalSeconds + 2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Drift.HoldWarned, Is.True, "The hold warning was not sent.");
            Assert.That(Data.EndTime, Is.Null, "The magnet must be free once it lets go.");
            Assert.That(SEntMan.EntityExists(grid), Is.True, "The object must drift, not vanish at the end of the hold.");
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Drifting));
            Assert.That(alerts.IsShowingAlert(player, HoldAlert), Is.False);
        });

        var driftEnd = SComp<MagnetObjectComponent>(grid).DriftEnd;
        await RunSeconds((float) (driftEnd - SGameTiming.CurTime).TotalSeconds + 2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(grid), Is.True, "A living player is still aboard.");
            Assert.That(DistanceFromStation(grid), Is.GreaterThan(startDistance + 5f), "The object did not drift away from the station.");
        });

        await Server.WaitPost(() =>
            SEntMan.System<SharedTransformSystem>().SetCoordinates(player, new EntityCoordinates(_stationGrid, new Vector2(0.5f, 0.5f))));
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(grid), Is.False, "Nobody alive is aboard, the object should be gone.");
            Assert.That(SEntMan.EntityExists(player), Is.True);
            Assert.That(SEntMan.EntityExists(body), Is.True, "Bodies are not deleted with the object.");
            Assert.That(SEntMan.GetComponent<TransformComponent>(body).MapID, Is.EqualTo(_mapId));
        });
    }

    [Test]
    public async Task ChargeBlastPinsObjectAndFreesMagnet()
    {
        await SetUpStation();
        var first = await HoldTestObject(new Vector2(30f, 0f));
        var second = await HoldTestObject(new Vector2(-30f, 0f));
        var (user, wrench) = await SpawnWorker(first, new Vector2(1.5f, 1.5f));
        var buoy = await SpawnBuoy(first, new Vector2(2.5f, 1.5f));

        await ToggleAnchor(buoy, user, wrench);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<TransformComponent>(buoy).Anchored, Is.True);
            Assert.That(StateOf(first), Is.EqualTo(MagnetObjectState.Held), "Wrenching the buoy down does not pin the object yet.");
            Assert.That(VisualsOf(buoy), Is.EqualTo(MooringBuoyState.Idle));
        });

        Assert.That(await Detonate(buoy, user), Is.False, "An empty chamber has nothing to set off.");

        var charge = await SpawnNear(Charge, buoy);
        var bystander = await SpawnNear(Bystander, buoy, Vector2.UnitX);
        Assert.That(await TryLoad(buoy, charge), Is.True);

        var intensity = 0f;
        await Server.WaitAssertion(() =>
        {
            intensity = SComp<ExplosiveComponent>(charge).TotalIntensity;
            Assert.That(intensity, Is.LessThanOrEqualTo(SComp<MooringBuoyComponent>(buoy).Capacity));
        });

        var fuseTime = SComp<MooringBuoyComponent>(buoy).FuseTime;
        var detonatedAt = SGameTiming.CurTime + fuseTime;
        await Server.WaitPost(() =>
            Assert.That(SEntMan.System<MagnetDriftSystem>().TryDetonate((buoy, SComp<MooringBuoyComponent>(buoy)), user), Is.True));
        await RunSeconds((float) fuseTime.TotalSeconds / 2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(charge), Is.True, "The charge waits for the fuse.");
            Assert.That(StateOf(first), Is.EqualTo(MagnetObjectState.Held));
        });

        await RunSeconds((float) fuseTime.TotalSeconds / 2);
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
            Assert.That(VisualsOf(buoy), Is.EqualTo(MooringBuoyState.Driving), "The ram is still coming down."));
        await RunSeconds(1);

        await Server.WaitAssertion(() =>
        {
            var comp = SComp<MooringBuoyComponent>(buoy);
            Assert.That(StateOf(first), Is.EqualTo(MagnetObjectState.Moored));
            Assert.That(Drift.MooredObject, Is.EqualTo(first));
            Assert.That(Data.EndTime, Is.Null, "Pinning frees the magnet.");
            Assert.That(StateOf(second), Is.EqualTo(MagnetObjectState.Drifting), "The rest of the hold is let go.");
            Assert.That(SEntMan.EntityExists(charge), Is.False, "The charge went off.");
            Assert.That(SEntMan.System<DamageableSystem>().GetTotalDamage(bystander).Float(), Is.Zero, "The buoy takes the whole blast.");
            Assert.That((comp.PinnedUntil - detonatedAt).TotalSeconds, Is.EqualTo(intensity * comp.SecondsPerIntensity).Within(1));
            Assert.That(VisualsOf(buoy), Is.EqualTo(MooringBuoyState.Pinned));

            var alerts = SEntMan.System<AlertsSystem>();
            Assert.That(alerts.IsShowingAlert(user, MooredAlert), Is.True, "Someone on a pinned object sees how long the buoy holds.");
            Assert.That(alerts.IsShowingAlert(user, HoldAlert), Is.False, "The magnet and buoy countdowns never show together.");
        });

        var (otherUser, otherWrench) = await SpawnWorker(second, new Vector2(1.5f, 1.5f));
        var otherBuoy = await SpawnBuoy(second, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(otherBuoy, otherUser, otherWrench);
        var otherCharge = await SpawnNear(Charge, otherBuoy);
        Assert.That(await TryLoad(otherBuoy, otherCharge), Is.True);
        Assert.That(await Detonate(otherBuoy, otherUser), Is.False, "Only one pinned object per station.");

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(second), Is.EqualTo(MagnetObjectState.Drifting));
            Assert.That(SEntMan.EntityExists(otherCharge), Is.True, "A refused charge is not set off.");
        });

        await RunSeconds((float) Drift.DriftTime.TotalSeconds + 2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(first), Is.True);
            Assert.That(StateOf(first), Is.EqualTo(MagnetObjectState.Moored));
            Assert.That(SComp<PhysicsComponent>(first).LinearVelocity.Length(), Is.LessThan(0.1f));
        });
    }

    [Test]
    public async Task ChamberTakesOnlyUnarmedCharges()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (user, wrench) = await SpawnWorker(grid, new Vector2(1.5f, 1.5f));
        var buoy = await SpawnBuoy(grid, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(buoy, user, wrench);

        var armed = await SpawnNear(Grenade, buoy);
        await Server.WaitPost(() =>
            Assert.That(SEntMan.System<TriggerSystem>().ActivateTimerTrigger(armed), Is.True));
        Assert.That(await TryLoad(buoy, armed), Is.False, "An armed charge would go off on its own timer.");
        await Server.WaitPost(() => SEntMan.DeleteEntity(armed));

        Assert.That(await TryLoad(buoy, await SpawnNear(Wrench, buoy)), Is.False, "Only explosives fit the chamber.");

        var casing = await SpawnNear(EmptyCasing, buoy);
        Assert.That(await TryLoad(buoy, casing), Is.True);
        Assert.That(await Detonate(buoy, user), Is.True, "The fuse runs whatever sits in the chamber.");

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Held), "An empty casing does not blow up.");
            Assert.That(SEntMan.System<ItemSlotsSystem>().GetItemOrNull(buoy, SComp<MooringBuoyComponent>(buoy).ChargeSlot), Is.EqualTo(casing));
        });

        await Server.WaitPost(() =>
            Assert.That(SEntMan.System<ItemSlotsSystem>().TryEject(buoy, SComp<MooringBuoyComponent>(buoy).ChargeSlot, null, out _), Is.True));
        Assert.That(await TryLoad(buoy, await SpawnNear(Grenade, buoy)), Is.True);
        Assert.That(await Detonate(buoy, user), Is.True, "Any unarmed explosive works, not only seismic charges.");
        Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Moored));
    }

    [Test]
    public async Task StickyChargeIsNeverStuckOntoTheBuoy()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (buoy, user, _) = await PinWithNewBuoy(grid, new Vector2(2.5f, 1.5f));
        var charge = await SpawnNear(StickyCharge, buoy);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(user, charge), Is.True);
            SEntMan.System<SharedInteractionSystem>().InteractUsing(user, charge, buoy, SEntMan.GetComponent<TransformComponent>(buoy).Coordinates);
            Assert.That(SEntMan.HasComponent<ActiveDoAfterComponent>(user), Is.False, "Clicking the buoy does not start sticking the charge to it.");
        });

        await RunSeconds((float) SComp<StickyComponent>(charge).StickDelay.TotalSeconds + 1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StickyComponent>(charge).StuckTo, Is.Null);
            Assert.That(SEntMan.System<SharedHandsSystem>().IsHolding(user, charge), Is.True, "The locked chamber leaves the charge in hand.");
        });
    }

    [Test]
    public async Task UnscrewingDuringTheFuseLetsTheChargeGoOff()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (user, wrench) = await SpawnWorker(grid, new Vector2(1.5f, 1.5f));
        var buoy = await SpawnBuoy(grid, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(buoy, user, wrench);

        var charge = await SpawnNear(Grenade, buoy);
        var bystander = await SpawnNear(Bystander, buoy, Vector2.UnitX);
        Assert.That(await TryLoad(buoy, charge), Is.True);

        await Server.WaitPost(() =>
            Assert.That(SEntMan.System<MagnetDriftSystem>().TryDetonate((buoy, SComp<MooringBuoyComponent>(buoy)), user), Is.True));
        await ToggleAnchor(buoy, user, wrench);
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(charge), Is.False, "The charge went off.");
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Held), "An unscrewed buoy pins nothing.");
            Assert.That(!SEntMan.EntityExists(bystander) || SEntMan.System<DamageableSystem>().GetTotalDamage(bystander) > 0, Is.True,
                "An unscrewed buoy does not take the blast.");
        });
    }

    [Test]
    public async Task SecondBuoyWaitsWhileAnotherFuseRuns()
    {
        await SetUpStation();
        var first = await HoldTestObject(new Vector2(30f, 0f));
        var second = await HoldTestObject(new Vector2(30f, 10f));

        var (user, wrench) = await SpawnWorker(first, new Vector2(1.5f, 1.5f));
        var buoy = await SpawnBuoy(first, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(buoy, user, wrench);

        var (otherUser, otherWrench) = await SpawnWorker(second, new Vector2(1.5f, 1.5f));
        var otherBuoy = await SpawnBuoy(second, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(otherBuoy, otherUser, otherWrench);

        var otherCharge = await SpawnNear(Charge, otherBuoy);
        Assert.That(await TryLoad(buoy, await SpawnNear(Charge, buoy)), Is.True);
        Assert.That(await TryLoad(otherBuoy, otherCharge), Is.True);

        await Server.WaitAssertion(() =>
        {
            var drift = SEntMan.System<MagnetDriftSystem>();
            Assert.That(drift.TryDetonate((buoy, SComp<MooringBuoyComponent>(buoy)), user), Is.True);
            Assert.That(drift.TryDetonate((otherBuoy, SComp<MooringBuoyComponent>(otherBuoy)), otherUser), Is.False,
                "The station is reserved while the first fuse runs.");
        });

        await RunSeconds((float) SComp<MooringBuoyComponent>(buoy).FuseTime.TotalSeconds + 1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(first), Is.EqualTo(MagnetObjectState.Moored));
            Assert.That(StateOf(second), Is.EqualTo(MagnetObjectState.Drifting), "Pinning the first object frees the magnet.");
            Assert.That(SEntMan.EntityExists(otherCharge), Is.True, "The refused charge stays unarmed in its chamber.");
            Assert.That(SComp<ItemSlotsComponent>(otherBuoy).Slots[SComp<MooringBuoyComponent>(otherBuoy).ChargeSlot].Locked, Is.False);
        });
    }

    [Test]
    public async Task TooStrongBlastTearsTheBuoyApart()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (user, wrench) = await SpawnWorker(grid, new Vector2(1.5f, 1.5f));
        var buoy = await SpawnBuoy(grid, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(buoy, user, wrench);

        var charge = await SpawnNear(OverloadCharge, buoy);
        var bystander = await SpawnNear(Bystander, buoy, Vector2.UnitX);
        await Server.WaitAssertion(() =>
            Assert.That(SComp<ExplosiveComponent>(charge).TotalIntensity, Is.GreaterThan(SComp<MooringBuoyComponent>(buoy).Capacity)));

        Assert.That(await TryLoad(buoy, charge), Is.True);
        Assert.That(await Detonate(buoy, user), Is.True);
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(buoy), Is.False, "The blast tears the buoy apart.");
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Held), "A torn buoy pins nothing.");
            Assert.That(Drift.MooredObject, Is.Null);
            Assert.That(!SEntMan.EntityExists(bystander) || SEntMan.System<DamageableSystem>().GetTotalDamage(bystander) > 0, Is.True,
                "What the buoy could not take goes off.");
        });
    }

    [Test]
    public async Task PinRunsOutWithAWarningAndANewChargeCatchesTheObject()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (user, wrench) = await SpawnWorker(grid, new Vector2(1.5f, 1.5f));
        var buoy = await SpawnBuoy(grid, new Vector2(2.5f, 1.5f));
        await ToggleAnchor(buoy, user, wrench);

        var charge = await SpawnNear(Charge, buoy);
        await Server.WaitPost(() =>
        {
            var comp = SComp<MooringBuoyComponent>(buoy);
            comp.SecondsPerIntensity = 6f / SComp<ExplosiveComponent>(charge).TotalIntensity;
            comp.LowTimeWarning = TimeSpan.FromSeconds(3);
        });

        Assert.That(await TryLoad(buoy, charge), Is.True);
        Assert.That(await Detonate(buoy, user), Is.True);
        Assert.That(await TryLoad(buoy, await SpawnNear(Charge, buoy)), Is.False, "The chamber stays shut while the buoy holds.");

        await RunSeconds(4.2f);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<MooringBuoyComponent>(buoy).LowTimeWarned, Is.True, "The warning was not sent.");
            Assert.That(VisualsOf(buoy), Is.EqualTo(MooringBuoyState.Pinned));
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Moored));
        });

        await RunSeconds(3f);

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Drifting), "The object drifts once the hold runs out.");
            Assert.That(Drift.MooredObject, Is.Null);
            Assert.That(SEntMan.GetComponent<TransformComponent>(buoy).Anchored, Is.True);
        });

        await RunSeconds(1f);
        await Server.WaitAssertion(() =>
            Assert.That(VisualsOf(buoy), Is.EqualTo(MooringBuoyState.Idle), "The ram is back up once it lets go."));

        Assert.That(await TryLoad(buoy, await SpawnNear(Charge, buoy)), Is.True, "The chamber opens once the buoy lets go.");
        Assert.That(await Detonate(buoy, user), Is.True);

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Moored), "A new charge catches the drifting object.");
            Assert.That(Drift.MooredObject, Is.EqualTo(grid));
            Assert.That(SComp<PhysicsComponent>(grid).LinearVelocity.Length(), Is.LessThan(0.1f));
        });
    }

    [Test]
    public async Task UnscrewedBuoyLetsGoAndCanPinAgain()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (buoy, user, wrench) = await PinWithNewBuoy(grid, new Vector2(2.5f, 1.5f));

        await ToggleAnchor(buoy, user, wrench);

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Drifting), "Unscrewing the buoy lets the object drift.");
            Assert.That(Drift.MooredObject, Is.Null);
            Assert.That(SComp<PhysicsComponent>(grid).LinearVelocity.Length(), Is.GreaterThan(0f));
        });

        await ToggleAnchor(buoy, user, wrench);
        Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Drifting), "Wrenching it back alone does not pin.");

        Assert.That(await TryLoad(buoy, await SpawnNear(Charge, buoy)), Is.True);
        Assert.That(await Detonate(buoy, user), Is.True);

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Moored), "A drifting object can still be caught.");
            Assert.That(SComp<PhysicsComponent>(grid).LinearVelocity.Length(), Is.LessThan(0.1f));
        });

        await Server.WaitPost(() => SEntMan.DeleteEntity(buoy));
        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(StateOf(grid), Is.EqualTo(MagnetObjectState.Drifting), "A destroyed buoy lets the object drift.");
            Assert.That(Drift.MooredObject, Is.Null);
        });
    }

    [Test]
    public async Task SplitKeepsOnlyThePieceWithTheBuoy()
    {
        await SetUpStation();
        var grid = await HoldTestObject(new Vector2(30f, 0f));
        var (buoy, _, _) = await PinWithNewBuoy(grid, new Vector2(5.5f, 1.5f));

        await Server.WaitPost(() =>
        {
            var maps = SEntMan.System<SharedMapSystem>();
            for (var y = 0; y < 3; y++)
            {
                maps.SetTile(grid, SComp<MapGridComponent>(grid), new Vector2i(3, y), Tile.Empty);
            }
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            var buoyGrid = SEntMan.GetComponent<TransformComponent>(buoy).GridUid;
            Assert.That(buoyGrid, Is.Not.Null);
            Assert.That(SEntMan.GetComponent<TransformComponent>(buoy).Anchored, Is.True);

            var pieces = new List<EntityUid>();
            var query = SEntMan.EntityQueryEnumerator<MagnetObjectComponent>();
            while (query.MoveNext(out var uid, out _))
            {
                pieces.Add(uid);
            }

            Assert.That(pieces, Has.Count.EqualTo(2), "The object should have split in two.");
            Assert.That(StateOf(buoyGrid!.Value), Is.EqualTo(MagnetObjectState.Moored));
            Assert.That(Drift.MooredObject, Is.EqualTo(buoyGrid));
            Assert.That(StateOf(pieces.Single(p => p != buoyGrid)), Is.EqualTo(MagnetObjectState.Drifting));
        });
    }
}
