#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Exodrone;
using Content.Server.Cargo.Components;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Cargo;
using Content.Shared.Cargo.BUI;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityTable;
using Content.Shared.Interaction;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Stacks;
using Content.Shared.Station;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests._Polonium.Exodrone;

[TestOf(typeof(ExodroneSystem))]
public sealed class ExodroneTest : GameTest
{
    private const string Station = "ExodroneTestStation";
    private const string Actor = "MobHuman";
    private static readonly ProtoId<DamageTypePrototype> Structural = "Structural";

    [TestPrototypes]
    private const string Prototypes = $@"
- type: entity
  id: {Station}
  parent: [ BaseStation, BaseStationCargo, BaseStationAllEventsEligible ]
";

    private EntityUid _grid;
    private EntityUid _station;
    private EntityUid _actor;
    private EntityUid _console;
    private EntityUid _scanConsole;
    private EntityUid _launcher;

    private ExodroneSectorComponent Sector => SEntMan.EntityQuery<ExodroneSectorComponent>(true).Single();

    private async Task SetUpStation()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            _grid = map.Grid;
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = 0; x < 20; x++)
            for (var y = 0; y < 5; y++)
            {
                maps.SetTile(map.Grid, new Vector2i(x, y), map.Tile.Tile);
            }

            _station = SEntMan.System<ServerStationSystem>()
                .InitializeNewStation(new StationConfig
                    {
                        StationPrototype = Station,
                        StationComponentOverrides = new ComponentRegistry(),
                    },
                    new[] { _grid });

            _actor = SSpawnAtPosition(Actor, Tile(0));
            _console = Machine("ComputerExodrone", 1);
            _scanConsole = Machine("ComputerExoscanner", 3);
            _launcher = Machine("ExodroneLauncher", 5);
        });

        await RunTicksSync(5);
    }

    /// <summary>
    /// The station, the sector and its map are not on the test map, and a server that is used again would keep them.
    /// </summary>
    public override async Task DoTeardown()
    {
        await Server.WaitPost(() =>
        {
            SEntMan.DeleteEntity(_station);
            _station = default;

            var query = SEntMan.AllEntityQueryEnumerator<ExodroneSectorComponent>();
            while (query.MoveNext(out var uid, out var sector))
            {
                SEntMan.DeleteEntity(sector.Map);
                SEntMan.DeleteEntity(uid);
            }
        });

        await base.DoTeardown();
    }

    private EntityCoordinates Tile(int x, int y = 0)
    {
        return new EntityCoordinates(_grid, new Vector2(x + 0.5f, y + 0.5f));
    }

    private EntityUid Machine(string prototype, int x, int y = 0)
    {
        var uid = SSpawnAtPosition(prototype, Tile(x, y));
        SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(uid, false);
        return uid;
    }

    private EntityUid SpawnDrone(params string[] tools)
    {
        var uid = SSpawnAtPosition("Exodrone", Tile(5));
        SComp<ExodroneComponent>(uid).Tools.AddRange(tools.Select(tool => new ProtoId<ExodroneToolPrototype>(tool)));
        return uid;
    }

    private EntityUid Fuel(string prototype = "ExodroneFuelBasic")
    {
        var fuel = SSpawnAtPosition(prototype, Tile(5));
        Assert.That(SEntMan.System<ItemSlotsSystem>().TryInsert(_launcher, SComp<ExodroneLauncherComponent>(_launcher).FuelSlot, fuel, null));
        return fuel;
    }

    private void Send(EntityUid console, Enum key, BoundUserInterfaceMessage message)
    {
        message.UiKey = key;
        message.Actor = _actor;
        SEntMan.EventBus.RaiseLocalEvent(console, (object) message, true);
    }

    private void Send(BoundUserInterfaceMessage message)
    {
        Send(_console, ExodroneConsoleUiKey.Key, message);
    }

    private void Control(EntityUid drone)
    {
        Send(new ExodroneSelectMessage(SEntMan.GetNetEntity(drone)));
        Assert.That(SComp<ExodroneConsoleComponent>(_console).Drone, Is.EqualTo(drone));
    }

    /// <summary>
    /// Ends the travel or the work that the drone is busy with.
    /// </summary>
    private async Task Skip(EntityUid drone)
    {
        await Server.WaitPost(() => SComp<ExodroneComponent>(drone).BusyEnd = TimeSpan.Zero);
        await RunTicksSync(2);
    }

    private ExodroneSite MakeSite(string id, params ExodroneSiteEvent[] events)
    {
        var sector = Sector;
        var kind = SProtoMan.Index<ExodroneSitePrototype>(id);
        var site = new ExodroneSite(sector.Sites.Count, kind, 2) { Name = kind.ID };
        site.Events.AddRange(events);
        sector.Sites.Add(site);
        return site;
    }

    /// <summary>
    /// Puts a controlled drone right on a site that has the given events.
    /// </summary>
    private async Task<EntityUid> PutOnSite(string kind, ExodroneSiteEvent[] events, params string[] tools)
    {
        EntityUid drone = default;
        await Server.WaitPost(() =>
        {
            // Makes the sector.
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Wide, null));
            drone = SpawnDrone(tools);
            Control(drone);
            var comp = SComp<ExodroneComponent>(drone);
            comp.Site = MakeSite(kind, events);
            comp.Status = ExodroneStatus.Exploration;
        });
        return drone;
    }

    private ExodroneSiteEncounter Encounter(string id, int remaining = 1)
    {
        return new ExodroneSiteEncounter(SProtoMan.Index<ExodroneEncounterPrototype>(id)) { Remaining = remaining };
    }

    private ExoscanConditionPrototype Condition(string id)
    {
        return SProtoMan.Index<ExoscanConditionPrototype>(id);
    }

    private IReadOnlyList<EntityUid> Cargo(EntityUid drone)
    {
        return SEntMan.System<SharedContainerSystem>().GetContainer(drone, ExodroneComponent.CargoContainer).ContainedEntities;
    }

    [Test]
    [Description("Flies to a site and back to the same launcher with a cargo and one use of fuel.")]
    public async Task FlightTest()
    {
        await SetUpStation();
        EntityUid drone = default;
        EntityUid other = default;
        ExodroneFuelComponent? fuel = null;
        ExodroneSite? site = null;

        await Server.WaitAssertion(() =>
        {
            other = Machine("ExodroneLauncher", 9);
            drone = SpawnDrone();
            var comp = SComp<ExodroneComponent>(drone);
            Control(drone);
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Wide, null));
            Send(new ExodroneSetToolMessage("Laser", true));
            Assert.That(comp.Tools, Has.Count.EqualTo(1));

            var item = SSpawnAtPosition("Crowbar", Tile(5));
            var args = new InteractUsingEvent(_actor, item, drone, Tile(5));
            SEntMan.EventBus.RaiseLocalEvent(drone, args);
            Assert.That(Cargo(drone), Does.Contain(item));

            var mouse = SSpawnAtPosition("MobMouse", Tile(5));
            SEntMan.EventBus.RaiseLocalEvent(drone, new InteractUsingEvent(_actor, mouse, drone, Tile(5)));
            Assert.That(Cargo(drone), Does.Not.Contain(mouse), "Nothing alive can be sent away.");
        });

        // The sector appears together with the first command that needs it.
        await Server.WaitAssertion(() =>
        {
            Send(new ExodroneTravelMessage(0));
            Assert.That(SComp<ExodroneComponent>(drone).Status, Is.EqualTo(ExodroneStatus.Idle), "There is no fuel yet.");

            // A pellet used on the drone goes to the launcher below it.
            var pellet = SSpawnAtPosition("ExodroneFuelBasic", Tile(5));
            SEntMan.EventBus.RaiseLocalEvent(drone, new InteractUsingEvent(_actor, pellet, drone, Tile(5)));
            Assert.That(Cargo(drone), Does.Not.Contain(pellet));
            fuel = SComp<ExodroneFuelComponent>(pellet);
            Send(new ExodroneTravelMessage(null));
            Assert.That(SComp<ExodroneComponent>(drone).Status, Is.EqualTo(ExodroneStatus.Idle), "It is already on the station.");

            site = MakeSite("AsteroidBelt");
            Send(new ExodroneTravelMessage(site.Id));

            var comp = SComp<ExodroneComponent>(drone);
            Assert.Multiple(() =>
            {
                Assert.That(comp.Status, Is.EqualTo(ExodroneStatus.Travel));
                Assert.That(comp.BusyEnd - comp.BusyStart, Is.EqualTo(fuel.TravelTime * site.Distance));
                Assert.That(fuel.Uses, Is.EqualTo(4));
                Assert.That(SEntMan.GetComponent<TransformComponent>(drone).GridUid, Is.Null);
            });
        });

        await Skip(drone);
        await Server.WaitAssertion(() =>
        {
            var comp = SComp<ExodroneComponent>(drone);
            Assert.That(comp.Status, Is.EqualTo(ExodroneStatus.Exploration));
            Assert.That(site!.Revealed);

            Send(new ExodroneSetToolMessage("Drill", true));
            Assert.That(comp.Tools, Has.Count.EqualTo(1), "Tools can only be changed on the station.");
            Send(new ExodroneTravelMessage(null));
        });

        await Skip(drone);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SComp<ExodroneComponent>(drone).Status, Is.EqualTo(ExodroneStatus.Idle));
                Assert.That(SEntMan.GetComponent<TransformComponent>(drone).Coordinates, Is.EqualTo(Tile(5)));
                Assert.That(Cargo(drone), Has.Count.EqualTo(1));
                Assert.That(fuel!.Uses, Is.EqualTo(4), "The way back is free.");
            });

            // Without its launcher, the drone uses another one.
            Send(new ExodroneTravelMessage(site!.Id));
            SEntMan.DeleteEntity(_launcher);
        });

        await Skip(drone);
        await Server.WaitPost(() => Send(new ExodroneTravelMessage(null)));
        await Skip(drone);
        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<TransformComponent>(drone).Coordinates, Is.EqualTo(Tile(9))));

        // Without any launcher, it falls somewhere on the station.
        // Until the air on the station is simulated, all of it counts as space.
        await RunSeconds(3);
        await Server.WaitPost(() =>
        {
            _launcher = other;
            Fuel();
            Send(new ExodroneTravelMessage(site!.Id));
            SEntMan.DeleteEntity(other);
        });
        await Skip(drone);
        await Server.WaitPost(() => Send(new ExodroneTravelMessage(null)));
        await Skip(drone);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ExodroneComponent>(drone).Status, Is.EqualTo(ExodroneStatus.Idle));
            Assert.That(SEntMan.GetComponent<TransformComponent>(drone).GridUid, Is.EqualTo(_grid));
        });
    }

    [Test]
    [Description("The right tool keeps the drone from harm, and too much harm destroys it and tells the console.")]
    public async Task DangerTest()
    {
        await SetUpStation();
        var drone = await PutOnSite("AsteroidBelt", [Encounter("SpaceCarp"), Encounter("SpaceCarp")], "Laser");

        await Server.WaitAssertion(() =>
        {
            var comp = SComp<ExodroneComponent>(drone);
            var damageable = SEntMan.System<DamageableSystem>();
            Send(new ExodroneExploreMessage(null));
            Assert.That(comp.Encounter, Is.Not.Null);
            Send(new ExodroneChooseMessage(1));
            Assert.That(comp.Encounter, Is.Not.Null, "A danger cannot be ignored.");
            Send(new ExodroneChooseMessage(0));
            Assert.That(comp.Encounter, Is.Null);
            Assert.That(damageable.GetTotalDamage(drone).Float(), Is.Zero);

            comp.Tools.Clear();
            Send(new ExodroneExploreMessage(null));
            Send(new ExodroneChooseMessage(0));
            Assert.That(damageable.GetTotalDamage(drone).Float(), Is.EqualTo(30f));

            comp.Site!.Events.Add(Encounter("SpaceCarp"));
            damageable.ChangeDamage(drone, new DamageSpecifier(SProtoMan.Index(Structural), 150), true);
            Send(new ExodroneExploreMessage(null));
            Send(new ExodroneChooseMessage(0));
            Assert.That(SEntMan.Deleted(drone));

            var console = SComp<ExodroneConsoleComponent>(_console);
            Assert.That(console.SignalLost);
            Assert.That(console.Drone, Is.Null);
            Send(new ExodroneConfirmLossMessage());
            Assert.That(console.SignalLost, Is.False);
        });
    }

    [Test]
    [Description("Resources need a tool, take time and end, and the hold does not take more than it can.")]
    public async Task ResourceTest()
    {
        await SetUpStation();
        var cache = Encounter("ConcealedCache", 10);
        var drone = await PutOnSite("Junkyard", [cache]);

        await Server.WaitAssertion(() =>
        {
            var comp = SComp<ExodroneComponent>(drone);
            Send(new ExodroneExploreMessage(null));
            Send(new ExodroneChooseMessage(0));
            Assert.That(comp.Status, Is.EqualTo(ExodroneStatus.Exploration), "It cannot be opened without a welder.");
            Send(new ExodroneChooseMessage(1));
            Assert.That(comp.Encounter, Is.Null);
            comp.Tools.Add("Welder");
        });

        for (var i = 0; i < 10; i++)
        {
            await Server.WaitAssertion(() =>
            {
                Send(new ExodroneExploreMessage(0));
                Send(new ExodroneChooseMessage(0));
                Assert.That(SComp<ExodroneComponent>(drone).Status, Is.EqualTo(ExodroneStatus.Busy));
            });
            await Skip(drone);
        }

        await Server.WaitAssertion(() =>
        {
            var comp = SComp<ExodroneComponent>(drone);
            Assert.That(Cargo(drone), Has.Count.EqualTo(comp.Slots - 1));
            Send(new ExodroneExploreMessage(0));
            Assert.That(comp.Encounter, Is.Null, "Nothing is left.");

            Send(new ExodroneJettisonMessage(SEntMan.GetNetEntity(Cargo(drone)[0])));
            Assert.That(Cargo(drone), Has.Count.EqualTo(comp.Slots - 2));
        });
    }

    [Test]
    [Description("Every trader takes every good that it can ask for and gives what it promised.")]
    public async Task TradeTest()
    {
        await SetUpStation();
        var drone = await PutOnSite("TradingStation", [], "Translator");

        await Server.WaitAssertion(() =>
        {
            var comp = SComp<ExodroneComponent>(drone);
            var containers = SEntMan.System<SharedContainerSystem>();
            var hold = containers.GetContainer(drone, ExodroneComponent.CargoContainer);
            foreach (var prototype in SProtoMan.EnumeratePrototypes<ExodroneEncounterPrototype>())
            {
                if (prototype.Encounter is not ExodroneTraderEncounter trader)
                    continue;

                foreach (var good in trader.Wants)
                foreach (var gives in trader.Gives)
                {
                    containers.CleanContainer(hold);
                    comp.Site!.Events.Clear();
                    var encounter = Encounter(prototype.ID);
                    encounter.Wants = good;
                    encounter.Gives = gives;
                    comp.Site.Events.Add(encounter);
                    Send(new ExodroneExploreMessage(null));
                    Send(new ExodroneChooseMessage(0));
                    Assert.That(encounter.Remaining, Is.EqualTo(1), "There is nothing to give yet.");

                    if (good.Prototype is { } wanted)
                    {
                        // Traders can ask for a whole family of items.
                        var item = SProtoMan.EnumeratePrototypes<EntityPrototype>()
                            .First(entity => !entity.Abstract && SProtoMan.EnumerateAllParents<EntityPrototype>(entity.ID, true).Any(parent => parent.id == wanted));
                        SEntMan.SpawnInContainerOrDrop(item.ID, drone, ExodroneComponent.CargoContainer);
                        Send(new ExodroneChooseMessage(0));
                        Assert.That(encounter.Remaining, Is.Zero, $"{prototype.ID} did not take {wanted}.");
                        Assert.That(Cargo(drone), Has.Count.EqualTo(1));
                    }

                    comp.Encounter = null;
                }
            }

            // A part of a stack does not make room for what the trader gives.
            containers.CleanContainer(hold);
            comp.Site!.Events.Clear();
            var market = Encounter("FarmersMarket");
            market.Wants = ((ExodroneTraderEncounter) market.Prototype.Encounter).Wants[0];
            market.Gives = "OrangeSeeds";
            comp.Site.Events.Add(market);
            var parts = SEntMan.SpawnInContainerOrDrop("MicroManipulatorStockPart", drone, ExodroneComponent.CargoContainer);
            SEntMan.System<SharedStackSystem>().SetCount((parts, null), 2);
            while (Cargo(drone).Count + comp.Tools.Count < comp.Slots)
            {
                SEntMan.SpawnInContainerOrDrop("Crowbar", drone, ExodroneComponent.CargoContainer);
            }

            Send(new ExodroneExploreMessage(null));
            Send(new ExodroneChooseMessage(0));
            Assert.That(market.Remaining, Is.EqualTo(1), "There is no room for the seeds.");
            Send(new ExodroneJettisonMessage(SEntMan.GetNetEntity(Cargo(drone)[^1])));
            Send(new ExodroneChooseMessage(0));
            Assert.That(market.Remaining, Is.Zero);
            Assert.That(Cargo(drone), Has.Count.EqualTo(comp.Slots - comp.Tools.Count));

            // The artisan makes the card look different.
            containers.CleanContainer(hold);
            comp.Site!.Events.Clear();
            comp.Site.Events.Add(Encounter("IdCardArtisan"));
            var card = SEntMan.SpawnInContainerOrDrop("PassengerIDCard", drone, ExodroneComponent.CargoContainer);
            Send(new ExodroneExploreMessage(null));
            Send(new ExodroneChooseMessage(0));
            Assert.That(SEntMan.HasComponent<ExodroneIdCardStyleComponent>(card));
        });
    }

    [Test]
    [Description("Random walks through the adventures never get stuck, whatever the tools.")]
    public async Task AdventureTest([Values("BritainReplica", "QuantumFizzics", "RobotsWingman", "SpaceYacht", "SpaceTree")] string id)
    {
        const int walks = 25;
        const int maxSteps = 60;

        await SetUpStation();
        var random = new System.Random(1);
        var tools = Array.Empty<string>();
        var visited = new HashSet<string>();
        await Server.WaitPost(() => tools = SProtoMan.EnumeratePrototypes<ExodroneToolPrototype>().Select(tool => tool.ID).ToArray());
        var adventure = SProtoMan.Index<ExodroneAdventurePrototype>(id);

        for (var walk = 0; walk < walks; walk++)
        {
            var drone = await PutOnSite("AlienRuins", [new ExodroneSiteAdventure(adventure)], tools.Where(_ => random.Next(2) == 0).ToArray());
            await Server.WaitPost(() => Send(new ExodroneExploreMessage(null)));

            for (var step = 0; step < maxSteps; step++)
            {
                var busy = false;
                await Server.WaitAssertion(() =>
                {
                    if (SEntMan.Deleted(drone) || SComp<ExodroneComponent>(drone) is not { Adventure: { } run })
                        return;

                    visited.Add(run.Node);
                    var choices = run.Prototype.Nodes[run.Node].Choices;
                    var node = run.Node;
                    var possible = Enumerable.Range(0, choices.Count).Where(i => IsPossible(run, choices[i])).ToArray();
                    Assert.That(possible, Is.Not.Empty, $"Stuck in {id}/{node}.");
                    Send(new ExodroneChooseMessage(possible[random.Next(possible.Length)]));
                    busy = !SEntMan.Deleted(drone) && SComp<ExodroneComponent>(drone).Status == ExodroneStatus.Busy;
                });

                if (busy)
                    await Skip(drone);
            }

            await Server.WaitPost(() =>
            {
                SEntMan.DeleteEntity(drone);
                Send(new ExodroneConfirmLossMessage());
            });
        }

        Assert.That(visited, Has.Count.GreaterThan(3));
    }

    private static bool IsPossible(ExodroneAdventureRun run, ExodroneAdventureChoice choice)
    {
        return choice.Requirements.All(requirement =>
        {
            var value = run.Qualities.GetValueOrDefault(requirement.Quality);
            return (value >= requirement.Min && value <= requirement.Max) != requirement.Invert;
        });
    }

    [Test]
    [Description("Adventures only point to nodes that exist, all nodes can be reached, and every adventure can end well.")]
    public async Task AdventurePrototypesTest()
    {
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var adventure in SProtoMan.EnumeratePrototypes<ExodroneAdventurePrototype>())
                {
                    var reached = new HashSet<string>();
                    var queue = new Queue<string>(adventure.Triggers.Select(trigger => trigger.Node).Append(adventure.Start));
                    while (queue.TryDequeue(out var id))
                    {
                        if (!adventure.Nodes.TryGetValue(id, out var node))
                        {
                            Assert.Fail($"{adventure.ID} has no node {id}.");
                            continue;
                        }

                        if (!reached.Add(id))
                            continue;

                        foreach (var next in node.Choices.Select(choice => choice.Node).OfType<string>())
                        {
                            queue.Enqueue(next);
                        }
                    }

                    var choices = reached.SelectMany(id => adventure.Nodes[id].Choices);
                    Assert.That(adventure.Nodes.Keys.Except(reached), Is.Empty, adventure.ID);
                    Assert.That(choices.Any(choice => choice is { Node: null, Result: ExodroneAdventureResult.Success }), adventure.ID);
                    Assert.That(SProtoMan.EnumeratePrototypes<ExodroneSitePrototype>().Any(site => adventure.RequiredTraits.IsSubsetOf(site.Traits)), adventure.ID);
                }

                foreach (var encounter in SProtoMan.EnumeratePrototypes<ExodroneEncounterPrototype>())
                {
                    Assert.That(SProtoMan.EnumeratePrototypes<ExodroneSitePrototype>().Any(site => ExodroneSystem.CanAppear(encounter, site)), $"{encounter.ID} fits no site.");
                }
            });
        });
    }

    [Test]
    [Description("Everything that a drone can find exists.")]
    public async Task LootTest()
    {
        await SetUpStation();
        await Server.WaitAssertion(() =>
        {
            var tables = SEntMan.System<EntityTableSystem>();
            var loot = SProtoMan.EnumeratePrototypes<ExodroneAdventurePrototype>()
                .SelectMany(adventure => adventure.Loot)
                .Distinct()
                .Select(table => SProtoMan.Index(table).Table)
                .Concat(SProtoMan.EnumeratePrototypes<ExodroneEncounterPrototype>()
                    .Select(encounter => encounter.Encounter)
                    .OfType<ExodroneResourceEncounter>()
                    .Select(resource => resource.Loot));

            var found = new HashSet<EntProtoId>();
            foreach (var table in loot)
            {
                Assert.That(tables.GetSpawns(table).Count(), Is.Positive);
                for (var i = 0; i < 50; i++)
                {
                    found.UnionWith(tables.GetSpawns(table));
                }
            }

            foreach (var item in found)
            {
                SEntMan.DeleteEntity(SSpawnAtPosition(item, Tile(12, 3)));
            }
        });
    }

    [Test]
    [Description("Wide scans fill the sector up to its last band, and every site is what it should be.")]
    public async Task ScanTest()
    {
        await SetUpStation();
        await Server.WaitPost(() => Machine("Exoscanner", 12, 2));
        await RunTicksSync(5);

        for (var band = 1; band <= 10; band++)
        {
            await Server.WaitAssertion(() =>
            {
                Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Wide, null));
                Assert.That(Sector.Scan, Is.Not.Null);
                Sector.Scan = new Exoscan(ExoscanType.Wide, null, 1f, TimeSpan.Zero, TimeSpan.Zero, _scanConsole);
            });
            await RunTicksSync(2);
        }

        await Server.WaitAssertion(() =>
        {
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Wide, null));
            Assert.That(Sector.Scan, Is.Null, "The whole sector is known.");
            Assert.That(Sector.Sites, Has.Count.GreaterThanOrEqualTo(10));
            foreach (var site in Sector.Sites)
            {
                Assert.That(site.Events, Is.Not.Empty);
                foreach (var encounter in site.Events.OfType<ExodroneSiteEncounter>())
                {
                    Assert.That(ExodroneSystem.CanAppear(encounter.Prototype, site.Prototype), $"{encounter.Prototype.ID} on {site.Prototype.ID}");
                }
            }

            // Every adventure happens once.
            var adventures = Sector.Sites.SelectMany(site => site.Events).OfType<ExodroneSiteAdventure>().Select(adventure => adventure.Prototype.ID).ToList();
            Assert.That(adventures, Is.Unique);
        });
    }

    [Test]
    [Description("A point scan reveals a site, and a scan fails when a dish stops helping.")]
    public async Task TargetedScanTest()
    {
        await SetUpStation();
        EntityUid first = default;
        EntityUid second = default;
        ExodroneSite? site = null;
        await Server.WaitPost(() =>
        {
            first = Machine("Exoscanner", 0, 3);
            second = Machine("Exoscanner", 18, 3);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Wide, null));
            Assert.That(Sector.Scan!.Power, Is.EqualTo(2f));
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStopMessage());
            Assert.That(Sector.Scan, Is.Null);

            site = MakeSite("AlienRuins", Encounter("ConcealedCache"));
            site.Conditions.Add(Condition("Nebula"));
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Point, site.Id));
            Assert.That(Sector.Scan!.Power, Is.EqualTo(2f), "The dishes are far enough from each other.");
            Assert.That(Sector.Scan.End - Sector.Scan.Start, Is.EqualTo(Sector.PointScanTime / 2));

            SEntMan.System<SharedTransformSystem>().Unanchor(second);
        });

        await RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Sector.Scan, Is.Null);
            Assert.That(SComp<ExoscannerConsoleComponent>(_scanConsole).Failed);
            Assert.That(site!.Revealed, Is.False);
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanConfirmFailureMessage());
            Assert.That(SComp<ExoscannerConsoleComponent>(_scanConsole).Failed, Is.False);

            var xform = SEntMan.System<SharedTransformSystem>();
            xform.SetCoordinates(second, Tile(4, 3));
            xform.AnchorEntity(second);
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Point, site.Id));
            Assert.That(Sector.Scan, Is.Null, "The dishes disturb each other.");

            SEntMan.DeleteEntity(second);
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Point, site.Id));
            Assert.That(Sector.Scan!.Power, Is.EqualTo(1f));
            Sector.Scan = new Exoscan(ExoscanType.Point, site, 1f, TimeSpan.Zero, TimeSpan.Zero, _scanConsole);
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(site!.PointScanned);
            Assert.That(site.Revealed);
            Assert.That(SEntMan.EntityExists(first));
        });
    }

    [Test]
    [Description("Conditions look at what is around a dish.")]
    public async Task ScanConditionTest([Values("Pulsar", "AsteroidBelt", "BlackHole", "Easy")] string condition)
    {
        await SetUpStation();
        ExodroneSite? site = null;
        EntityUid dish = default;
        await Server.WaitPost(() => dish = Machine("Exoscanner", 12, 2));
        await RunTicksSync(5);

        float Scan()
        {
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Point, site!.Id));
            var power = Sector.Scan?.Power ?? 0f;
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStopMessage());
            return power;
        }

        await Server.WaitAssertion(() =>
        {
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStartMessage(ExoscanType.Wide, null));
            Send(_scanConsole, ExoscannerConsoleUiKey.Key, new ExoscanStopMessage());
            site = MakeSite("AsteroidBelt");
            site.Conditions.Add(Condition(condition));

            switch (condition)
            {
                case "Pulsar":
                    Assert.That(Scan(), Is.EqualTo(1f));
                    break;
                case "AsteroidBelt":
                    Assert.That(Scan(), Is.Zero);
                    SEntMan.System<ServerStationSystem>().RemoveGridFromStation(_station, _grid);
                    Assert.That(Scan(), Is.EqualTo(1f));
                    break;
                case "BlackHole":
                    Assert.That(Scan(), Is.Zero);
                    var walls = 0;
                    for (var x = 11; x <= 13; x++)
                    for (var y = 1; y <= 3; y++)
                    {
                        if ((x, y) != (12, 2) && walls++ < 7)
                            SSpawnAtPosition("WallSolid", Tile(x, y));
                    }

                    Assert.That(Scan(), Is.EqualTo(1f));
                    break;
                case "Easy":
                    Assert.That(Scan(), Is.EqualTo(2f));
                    break;
            }

            Assert.That(SEntMan.EntityExists(dish));
        });
    }

    [Test]
    [Description("A contract chip opens a market on the station once, and consoles can order from it.")]
    public async Task TradeChipTest()
    {
        await SetUpStation();
        await Server.WaitAssertion(() =>
        {
            var console = Machine("ComputerCargoOrders", 7);
            var database = SComp<StationCargoOrderDatabaseComponent>(_station);
            foreach (var id in new[] { "ExodroneTradeChipScrapyard", "ExodroneTradeChipCatering", "ExodroneTradeChipShrubbery" })
            {
                var chip = SSpawnAtPosition(id, Tile(7));
                var market = SComp<ExodroneTradeChipComponent>(chip).Market;
                Assert.That(database.Markets, Does.Not.Contain(market));
                Assert.That(SComp<CargoOrderConsoleComponent>(console).AllowedGroups, Does.Contain(market));

                SEntMan.EventBus.RaiseLocalEvent(chip, new AfterInteractEvent(_actor, chip, console, Tile(7), true));
                Assert.That(database.Markets, Does.Contain(market));
                Assert.That(SEntMan.IsQueuedForDeletion(chip));

                // Windows that are already open show the new crate too.
                Assert.That(SEntMan.System<SharedUserInterfaceSystem>().TryGetUiState<CargoConsoleInterfaceState>(console, CargoConsoleUiKey.Orders, out var state));
                Assert.That(state!.Products.Any(product => SProtoMan.Index(product).Group == market));

                var second = SSpawnAtPosition(id, Tile(7));
                SEntMan.EventBus.RaiseLocalEvent(second, new AfterInteractEvent(_actor, second, console, Tile(7), true));
                Assert.That(SEntMan.IsQueuedForDeletion(second), Is.False);
            }
        });
    }
}
