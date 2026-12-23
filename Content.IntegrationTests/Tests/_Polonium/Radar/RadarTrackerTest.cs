#nullable enable
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Radar;
using Content.Shared._Polonium.Radar;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.IntegrationTests.Tests._Polonium.Radar;

[TestOf(typeof(RadarTrackerSystem))]
public sealed class RadarTrackerTest : GameTest
{
    private const string Tracker = "TrackerBeacon";
    private const string EmptyTracker = "TrackerBeaconEmpty";
    private const string Cell = "PowerCellSmall";
    private const string Scanner = "HandHeldMassScanner";
    private const string Mob = "MobHuman";
    private const string Backpack = "ClothingBackpack";
    private const string Closet = "ClosetMaintenance";

    private static readonly string[] RefusedCells = ["PowerCellMicroreactor", "PowerCageSmall", "CrystalCell"];

    // Longer than the time between two updates of the scanner.
    private const float UpdateWait = 2.5f;

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    /// <summary>
    /// Counts the scanner messages that reach the client, whether or not it has the window open.
    /// </summary>
    public sealed partial class RadarTrackerListenerSystem : EntitySystem
    {
        public int Arrived;
        public RadarTrackersMessage? Last;

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<BoundUserInterfaceMessageReceivedEvent>(OnArrived);
            SubscribeLocalEvent<RadarTrackersMessage>(OnTrackers);
        }

        private void OnArrived(ref BoundUserInterfaceMessageReceivedEvent args)
        {
            if (args.UiKey is RadarConsoleUiKey)
                Arrived++;
        }

        private void OnTrackers(RadarTrackersMessage args)
        {
            Last = args;
        }
    }

    private RadarTrackerListenerSystem Listener => CEntMan.System<RadarTrackerListenerSystem>();

    private EntityUid SpawnTracker(MapCoordinates coordinates, bool on = true)
    {
        var tracker = SEntMan.Spawn(Tracker, coordinates);
        if (on)
            Assert.That(SEntMan.System<ItemToggleSystem>().TryActivate(tracker));
        return tracker;
    }

    private (EntityUid User, EntityUid Scanner) SpawnUserWithScanner(MapCoordinates coordinates)
    {
        var user = SEntMan.Spawn(Mob, coordinates);
        var scanner = SEntMan.Spawn(Scanner, coordinates);
        Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(user, scanner));
        return (user, scanner);
    }

    private void UseInHand(EntityUid user, EntityUid item)
    {
        SEntMan.System<SharedInteractionSystem>().UseInHandInteraction(user, item, checkUseDelay: false);
    }

    private void AssertScannerOpen(EntityUid user, EntityUid scanner, bool open = true)
    {
        Assert.That(SEntMan.System<SharedUserInterfaceSystem>().IsUiOpen(scanner, RadarConsoleUiKey.Key, user), Is.EqualTo(open));
    }

    private void AssertSeenAt(RadarTrackerData seen, EntityUid carrier)
    {
        var transform = SEntMan.System<SharedTransformSystem>();
        var shown = transform.ToMapCoordinates(SEntMan.GetCoordinates(seen.Coordinates));
        var actual = transform.GetMapCoordinates(carrier);
        Assert.That(shown.MapId, Is.EqualTo(actual.MapId));
        Assert.That((shown.Position - actual.Position).Length(), Is.LessThan(0.5f));
    }

    /// <summary>
    /// A scanner shows a tracker only while it is switched on, within its range and on the same map.
    /// </summary>
    [Test]
    public async Task ShowsSwitchedOnTrackersInRange()
    {
        var map = await Pair.CreateTestMap();
        var otherMap = await Pair.CreateTestMap();
        EntityUid user = default;
        EntityUid scanner = default;
        EntityUid near = default;

        await Server.WaitAssertion(() =>
        {
            (user, scanner) = SpawnUserWithScanner(map.MapCoords);
            Server.ResolveDependency<ISharedPlayerManager>().SetAttachedEntity(ServerSession!, user);

            near = SpawnTracker(map.MapCoords);
            var range = SEntMan.GetComponent<RadarTrackerComponent>(near).Range;
            Assert.That(range, Is.LessThan(SEntMan.GetComponent<RadarConsoleComponent>(scanner).MaxRange));
            SEntMan.System<SharedTransformSystem>().SetMapCoordinates(near, map.MapCoords.Offset(new Vector2(range - 5f, 0f)));

            SpawnTracker(map.MapCoords.Offset(new Vector2(range + 5f, 0f)));
            SpawnTracker(map.MapCoords.Offset(new Vector2(10f, 0f)), on: false);
            SpawnTracker(otherMap.MapCoords);

            UseInHand(user, scanner);
            AssertScannerOpen(user, scanner);
        });
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() => Assert.That(Listener.Last?.Trackers, Has.Count.EqualTo(1)));
        await Server.WaitAssertion(() =>
        {
            AssertSeenAt(Listener.Last!.Trackers.Single(), near);
            Assert.That(SEntMan.System<ItemToggleSystem>().TryDeactivate(near));
        });
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() => Assert.That(Listener.Last?.Trackers, Is.Empty, "A switched off tracker disappears."));
    }

    /// <summary>
    /// A client gets the trackers only while its player looks at a scanner, and not on every tick.
    /// </summary>
    [Test]
    public async Task OnlyTheViewerReceivesTrackers()
    {
        var map = await Pair.CreateTestMap();
        EntityUid user = default;
        EntityUid scanner = default;

        await Server.WaitAssertion(() =>
        {
            (user, scanner) = SpawnUserWithScanner(map.MapCoords);
            Server.ResolveDependency<ISharedPlayerManager>().SetAttachedEntity(ServerSession!, user);

            var (other, otherScanner) = SpawnUserWithScanner(map.MapCoords);
            SpawnTracker(map.MapCoords);
            UseInHand(other, otherScanner);
            AssertScannerOpen(other, otherScanner);
        });
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() => Assert.That(Listener.Arrived, Is.Zero, "Someone else's scanner sends this client nothing."));

        await Server.WaitAssertion(() =>
        {
            UseInHand(user, scanner);
            AssertScannerOpen(user, scanner);
        });
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() =>
        {
            Assert.That(Listener.Last?.Trackers, Has.Count.EqualTo(1));
            Assert.That(Listener.Arrived, Is.InRange(1, 4));
        });

        await Server.WaitAssertion(() =>
        {
            SEntMan.System<SharedUserInterfaceSystem>().CloseUi(scanner, RadarConsoleUiKey.Key, user);
            AssertScannerOpen(user, scanner, open: false);
        });

        // Let the client catch up with what was sent before the window closed.
        await Pair.RunTicksSync(10);
        var arrived = Listener.Arrived;
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() => Assert.That(Listener.Arrived, Is.EqualTo(arrived), "A closed scanner sends nothing."));
    }

    /// <summary>
    /// A tracker switched on in hand keeps working from a backpack and a closet, and shows the text of its label.
    /// </summary>
    [Test]
    public async Task WorksFromContainersWithLabel()
    {
        const string label = "Kowalski";

        var map = await Pair.CreateTestMap();
        EntityUid carrier = default;
        EntityUid closet = default;

        await Server.WaitAssertion(() =>
        {
            var (user, scanner) = SpawnUserWithScanner(map.MapCoords);
            Server.ResolveDependency<ISharedPlayerManager>().SetAttachedEntity(ServerSession!, user);

            var hands = SEntMan.System<SharedHandsSystem>();
            var toggle = SEntMan.System<ItemToggleSystem>();

            carrier = SEntMan.Spawn(Mob, map.MapCoords.Offset(new Vector2(30f, 0f)));
            var backpack = SEntMan.Spawn(Backpack, map.MapCoords);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(carrier, backpack, "back", force: true));

            var carried = SpawnTracker(SEntMan.System<SharedTransformSystem>().GetMapCoordinates(carrier), on: false);
            Assert.That(hands.TryPickupAnyHand(carrier, carried));
            UseInHand(carrier, carried);
            Assert.That(toggle.IsActivated(carried), "Using the tracker in hand switches it on.");
            SEntMan.System<LabelSystem>().Label(carried, label);
            Assert.That(SEntMan.System<SharedStorageSystem>().Insert(backpack, carried, out _, playSound: false));

            closet = SEntMan.Spawn(Closet, map.MapCoords.Offset(new Vector2(0f, 40f)));
            var stored = SpawnTracker(map.MapCoords);
            Assert.That(SEntMan.System<SharedEntityStorageSystem>().Insert(stored, closet));

            UseInHand(user, scanner);
        });
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() => Assert.That(Listener.Last?.Trackers, Has.Count.EqualTo(2)));
        await Server.WaitAssertion(() =>
        {
            AssertSeenAt(Listener.Last!.Trackers.Single(tracker => tracker.Label == label), carrier);
            AssertSeenAt(Listener.Last!.Trackers.Single(tracker => tracker.Label == null), closet);
        });
    }

    /// <summary>
    /// A tracker works only on a charged power cell, disappears once the cell runs dry or is taken out,
    /// and does not take cells that would keep it running for hours.
    /// </summary>
    [Test]
    public async Task RunsOnPowerCell()
    {
        var map = await Pair.CreateTestMap();
        EntityUid draining = default;
        EntityUid ejected = default;

        await Server.WaitAssertion(() =>
        {
            var (user, scanner) = SpawnUserWithScanner(map.MapCoords);
            Server.ResolveDependency<ISharedPlayerManager>().SetAttachedEntity(ServerSession!, user);

            var toggle = SEntMan.System<ItemToggleSystem>();
            var slots = SEntMan.System<ItemSlotsSystem>();
            var powerCell = SEntMan.System<PowerCellSystem>();

            ejected = SEntMan.Spawn(EmptyTracker, map.MapCoords);
            var cellSlot = SEntMan.GetComponent<PowerCellSlotComponent>(ejected).CellSlotId;
            Assert.That(toggle.TryActivate(ejected), Is.False, "There is no cell in it yet.");
            foreach (var refused in RefusedCells)
            {
                Assert.That(slots.TryInsert(ejected, cellSlot, SEntMan.Spawn(refused, map.MapCoords), null), Is.False, refused);
            }

            Assert.That(slots.TryInsert(ejected, cellSlot, SEntMan.Spawn(Cell, map.MapCoords), null));
            Assert.That(toggle.TryActivate(ejected));

            // Enough charge to show up on the scanner first and run dry before the second check.
            draining = SpawnTracker(map.MapCoords);
            Assert.That(powerCell.TryGetBatteryFromSlot(draining, out var battery));
            var drawRate = SEntMan.GetComponent<PowerCellDrawComponent>(draining).DrawRate;
            SEntMan.System<SharedBatterySystem>().SetCharge(battery!.Value.AsNullable(), drawRate * UpdateWait * 1.5f);

            UseInHand(user, scanner);
        });
        await Pair.RunSeconds(UpdateWait);

        await Client.WaitPost(() => Assert.That(Listener.Last?.Trackers, Has.Count.EqualTo(2)));
        await Server.WaitAssertion(() => Assert.That(SEntMan.System<PowerCellSystem>().TryEjectBatteryFromSlot(ejected, out _)));
        await Pair.RunSeconds(UpdateWait * 1.5f);

        await Client.WaitPost(() => Assert.That(Listener.Last?.Trackers, Is.Empty));
        await Server.WaitAssertion(() =>
        {
            var toggle = SEntMan.System<ItemToggleSystem>();
            Assert.That(toggle.IsActivated(draining), Is.False);
            Assert.That(toggle.IsActivated(ejected), Is.False);
            Assert.That(toggle.TryActivate(draining), Is.False, "A dead cell does not switch it on again.");
        });
    }
}
