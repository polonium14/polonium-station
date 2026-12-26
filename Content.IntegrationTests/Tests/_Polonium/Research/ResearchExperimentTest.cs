using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Research;
using Content.Server.Research.Systems;
using Content.Shared._Polonium.Research;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Research;

[TestFixture]
[TestOf(typeof(ResearchExperimentSystem))]
public sealed class ResearchExperimentTest : GameTest
{
    private static readonly EntProtoId ServerProto = "ResearchAndDevelopmentServer";
    private static readonly EntProtoId TreeConsoleProto = "ComputerResearchAndDevelopment";
    private static readonly EntProtoId ConsoleProto = "ComputerResearchExperiments";
    private static readonly ProtoId<TechDisciplinePrototype> Arsenal = "Arsenal";

    private static readonly Dictionary<string, EntProtoId[]> Samples = new()
    {
        ["Produce"] = ["FoodBanana", "FoodCarrot", "FoodTomato", "FoodCorn", "FoodPotato"],
        ["Mech"] = ["MechRipley"],
        ["Cyborg"] = ["BorgChassisGeneric"],
        ["Guns"] = ["WeaponPistolMk58", "WeaponRevolverInspector", "WeaponLaserGun"],
        ["Anomalies"] = ["AnomalyPyroclastic", "AnomalyGravity"],
        ["Artifact"] = ["ComplexXenoArtifact"],
        ["Meals"] = ["FoodBakedBrownie", "FoodBakedBunHoney", "FoodBakedCannoli"],
        ["Species"] = ["MobHuman", "MobVox"],
        ["Ores"] = ["GoldOre", "SteelOre", "PlasmaOre"],
        ["PowerSources"] = ["AmeController", "Supermatter"],
        ["SecurityGear"] = ["Stunbaton", "Handcuffs", "GrenadeFlashBang"],
        ["WreckCreatures"] = ["MobCarpSalvage", "MobTickSalvage"],
    };

    private static readonly EntProtoId ScannerProto = "ExperimentScanner";
    private static readonly EntProtoId HumanCorpseProto = "SalvageHumanCorpse";
    private static readonly EntProtoId TableProto = "Table";
    private const int PlentyOfPoints = 10_000_000;

    private ResearchExperimentSystem Experiments => SEntMan.System<ResearchExperimentSystem>();
    private ResearchSystem Research => SEntMan.System<ResearchSystem>();

    [Test]
    public async Task FinishedExperimentLowersPriceOnce([Values(ResearchTreeMode.Disabled, ResearchTreeMode.Visible)] ResearchTreeMode mode)
    {
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) mode);
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            var technology = SProtoMan.Index(GetArsenal(console)!.Technology);
            var reduced = technology.Cost - GetArsenal(console)!.Reward;
            Assert.That(reduced, Is.EqualTo(technology.Cost * 0.7f).Within(1));

            Research.ModifyServerPoints(server, reduced);
            Assert.That(Research.CanServerUnlockTechnology(treeConsole, technology), Is.False, "Discounted before the experiment.");

            ScanArsenal(server, console, map.GridCoords);

            Assert.That(Experiments.GetCost(server, technology), Is.EqualTo(reduced));
            Assert.That(GetArsenal(console)?.Technology.Id, Is.Not.EqualTo(technology.ID), "The same technology got another experiment.");
            Assert.That(GetShownCost(treeConsole, technology, mode), Is.EqualTo(reduced), "The research console shows an old price.");

            Assert.That(Research.UnlockTechnology(treeConsole, technology, treeConsole));
            Assert.That(SEntMan.GetComponent<ResearchServerComponent>(server).Points, Is.Zero);
        });
    }

    /// <summary>
    /// Without the tree, a discount only helps right away if the technology is on a card. Every purchase draws new cards.
    /// </summary>
    [Test]
    public async Task ExperimentsFollowCards()
    {
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Disabled);
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            var database = SEntMan.GetComponent<TechnologyDatabaseComponent>(server);
            Research.ModifyServerPoints(server, PlentyOfPoints);
            var arsenal = GetArsenal(console)!;
            Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(Samples[arsenal.Experiment][0], map.GridCoords), server));

            for (var i = 0; i < 5; i++)
            {
                var entries = GetEntries(console);
                Assert.That(entries, Is.Not.Empty);
                Assert.That(entries.Where(e => !e.Refund).Select(e => e.Technology.Id), Is.SubsetOf(database.CurrentTechnologyCards));
                Assert.That(GetArsenal(console)!.Experiment, Is.EqualTo(arsenal.Experiment));
                Assert.That(GetArsenal(console)!.Progress, Is.EqualTo(1), "New cards lost the progress.");

                var card = database.CurrentTechnologyCards
                    .Select(c => SProtoMan.Index<TechnologyPrototype>(c))
                    .First(c => c.Discipline != Arsenal);
                Assert.That(Research.UnlockTechnology(treeConsole, card, treeConsole));
            }
        });
    }

    /// <summary>
    /// A ninja can steal a researched technology before its experiment is finished.
    /// </summary>
    [Test]
    public async Task DiscountsWorkAfterTheft()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            var technology = SProtoMan.Index(GetArsenal(console)!.Technology);
            Research.ModifyServerPoints(server, technology.Cost);
            Assert.That(Research.UnlockTechnology(treeConsole, technology, treeConsole));
            Assert.That(GetArsenal(console)!.Refund);

            Assert.That(Research.TryRemoveTechnology((server, SEntMan.GetComponent<TechnologyDatabaseComponent>(server)), technology));
            Assert.That(GetArsenal(console)!.Refund, Is.False, "The experiment console still shows the stolen technology as researched.");

            var entry = GetArsenal(console)!;
            var target = SProtoMan.Index(entry.Technology);
            ScanArsenal(server, console, map.GridCoords);
            Assert.That(Experiments.GetCost(server, target), Is.EqualTo(target.Cost - entry.Reward));
        });
    }

    [Test]
    public async Task LateExperimentPaysBack()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            var entry = GetArsenal(console)!;
            var technology = SProtoMan.Index(entry.Technology);
            Research.ModifyServerPoints(server, technology.Cost);
            Assert.That(Research.UnlockTechnology(treeConsole, technology, treeConsole));

            Assert.That(GetArsenal(console)!.Technology, Is.EqualTo(entry.Technology), "Buying the technology lost the experiment.");
            Assert.That(GetArsenal(console)!.Refund);

            ScanArsenal(server, console, map.GridCoords);
            Assert.That(SEntMan.GetComponent<ResearchServerComponent>(server).Points, Is.EqualTo(entry.Reward));
            Assert.That(Experiments.GetCost(server, technology), Is.EqualTo(technology.Cost), "Paid back and discounted.");
        });
    }

    [Test]
    public async Task ScannerCountsObject()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (_, _, console) = Spawn(map.GridCoords);
            var scanner = SEntMan.SpawnAtPosition(ScannerProto, map.GridCoords);
            var target = SEntMan.SpawnAtPosition(Samples[GetArsenal(console)!.Experiment][0], map.GridCoords);

            var scan = new BeforeRangedInteractEvent(scanner, scanner, target, map.GridCoords, true);
            SEntMan.EventBus.RaiseLocalEvent(scanner, scan);

            Assert.That(scan.Handled);
            Assert.That(GetArsenal(console)!.Progress, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ObjectsAndKindsCountOnce()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, _, console) = Spawn(map.GridCoords);
            var experiment = GetArsenal(console)!.Experiment;
            var samples = Samples[experiment];
            var first = SEntMan.SpawnAtPosition(samples[0], map.GridCoords);
            var sameKind = SEntMan.SpawnAtPosition(samples[0], map.GridCoords);

            Assert.That(Experiments.TryScan(server, first, server));
            Assert.That(Experiments.TryScan(server, first, server), Is.False);
            Assert.That(Experiments.TryScan(server, sameKind, server), Is.False);
            Assert.That(GetArsenal(console)!.Progress, Is.EqualTo(1));

            foreach (var sample in samples.Skip(1))
            {
                Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(sample, map.GridCoords), server));
            }

            Assert.That(GetArsenal(console)!.Experiment, Is.Not.EqualTo(experiment), "The same experiment came twice in a row.");
            ScanArsenal(server, console, map.GridCoords);

            // Arsenal has two experiments, so the first one is back.
            Assert.That(GetArsenal(console)!.Experiment, Is.EqualTo(experiment));
            Assert.That(Experiments.TryScan(server, first, server), Is.False, "An object counted in two experiments.");
            Assert.That(Experiments.TryScan(server, sameKind, server), "A new object of a known kind did not count in the next experiment.");
        });
    }

    /// <summary>
    /// Turning the tree on during a round must not leave experiments on technologies that it locks or hides.
    /// </summary>
    [Test]
    public async Task ExperimentsFollowTreeMode()
    {
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Disabled);
        var map = await Pair.CreateTestMap();
        EntityUid treeConsole = default, console = default;
        await Server.WaitAssertion(() =>
        {
            (var server, treeConsole, console) = Spawn(map.GridCoords);
            Research.ModifyServerPoints(server, PlentyOfPoints);
        });

        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Hidden);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetEntries(console), Is.Not.Empty);
            foreach (var entry in GetEntries(console))
            {
                Assert.That(Research.CanServerUnlockTechnology(treeConsole, SProtoMan.Index(entry.Technology)), $"{entry.Technology} cannot be researched.");
            }
        });
    }

    /// <summary>
    /// An experiment with nothing left to make cheaper is dropped with its progress. Its objects have to count again later.
    /// </summary>
    [Test]
    public async Task DroppedExperimentReleasesObjects()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, _, console) = Spawn(map.GridCoords);
            var experiment = GetArsenal(console)!.Experiment;
            var first = SEntMan.SpawnAtPosition(Samples[experiment][0], map.GridCoords);
            Assert.That(Experiments.TryScan(server, first, server));

            // An empty database supports no disciplines.
            SEntMan.RemoveComponent<TechnologyDatabaseComponent>(server);
            SEntMan.AddComponent<TechnologyDatabaseComponent>(server);
            Experiments.Refresh(server);
            Assert.That(GetEntries(console), Is.Empty);

            SEntMan.AddComponents(server, new ComponentRegistry { ["TechnologyDatabase"] = SProtoMan.Index(ServerProto).Components["TechnologyDatabase"] });
            Experiments.Refresh(server);

            // Arsenal has two experiments, so the first one comes back after the other.
            ScanArsenal(server, console, map.GridCoords);
            Assert.That(GetArsenal(console)!.Experiment, Is.EqualTo(experiment));
            Assert.That(Experiments.TryScan(server, first, server), "An object of the dropped experiment did not count again.");
        });
    }

    /// <summary>
    /// The scanner explains a useless scan, but stays quiet when the scan itself already gave the reason.
    /// </summary>
    [Test]
    public async Task UselessScanIsExplained()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var interaction = SEntMan.System<SharedInteractionSystem>();
            var user = SEntMan.SpawnAtPosition(Samples["Species"][0], map.GridCoords);
            var scanner = SEntMan.SpawnAtPosition(ScannerProto, map.GridCoords);
            Assert.That(interaction.InteractDoAfter(user, scanner, scanner, map.GridCoords, true), "No message without a server.");

            var (_, _, console) = Spawn(map.GridCoords);
            Assert.That(interaction.InteractDoAfter(user, scanner, console, map.GridCoords, true), "No message for an object that does not fit.");

            var fitting = SEntMan.SpawnAtPosition(Samples[GetArsenal(console)!.Experiment][0], map.GridCoords);
            Assert.That(interaction.InteractDoAfter(user, scanner, fitting, map.GridCoords, true), Is.False, "Two messages for one scan.");

            // The message must not stop the scanner from being put away.
            var hands = SEntMan.System<SharedHandsSystem>();
            var table = SEntMan.SpawnAtPosition(TableProto, map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(user, scanner));
            interaction.InteractDoAfter(user, scanner, table, map.GridCoords, true);
            Assert.That(hands.IsHolding(user, scanner), Is.False, "The scanner cannot be put on a table.");
        });
    }

    [Test]
    public async Task SpeciesCountOnce()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            // Experiments are random, so try servers until one asks for species.
            for (var i = 0; i < 100; i++)
            {
                var (server, treeConsole, console) = Spawn(map.GridCoords);
                if (GetEntries(console).Any(e => e.Experiment == "Species"))
                {
                    Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(Samples["Species"][0], map.GridCoords), server));
                    Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(HumanCorpseProto, map.GridCoords), server), Is.False, "Two humans counted as two species.");
                    Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(Samples["Species"][1], map.GridCoords), server));
                    return;
                }

                SEntMan.DeleteEntity(console);
                SEntMan.DeleteEntity(treeConsole);
                SEntMan.DeleteEntity(server);
            }

            Assert.Fail("No server asked for species.");
        });
    }

    /// <summary>
    /// While everything available is researched step by step, experiments only point at technologies that can be or were researched,
    /// and no technology gets a second one.
    /// </summary>
    [Test]
    public async Task ExperimentsAlwaysHelp([Values(ResearchTreeMode.Disabled, ResearchTreeMode.Visible)] ResearchTreeMode mode)
    {
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) mode);
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            Research.ModifyServerPoints(server, PlentyOfPoints);
            var finished = new HashSet<string>();

            while (true)
            {
                var entries = GetEntries(console);
                Assert.Multiple(() =>
                {
                    Assert.That(entries.Select(e => SProtoMan.Index(e.Experiment).Discipline), Is.Unique);
                    foreach (var entry in entries)
                    {
                        Assert.That(entry.Refund || Research.CanServerUnlockTechnology(treeConsole, SProtoMan.Index(entry.Technology)),
                            $"{entry.Technology} cannot be researched.");
                        Assert.That(finished, Does.Not.Contain(entry.Technology.Id));
                    }
                });

                if (GetArsenal(console) is { } arsenal)
                {
                    ScanArsenal(server, console, map.GridCoords);
                    finished.Add(arsenal.Technology);
                }

                var next = SProtoMan.EnumeratePrototypes<TechnologyPrototype>()
                    .FirstOrDefault(t => Research.CanServerUnlockTechnology(treeConsole, t));
                if (next == null)
                    break;

                Assert.That(Research.UnlockTechnology(treeConsole, next, treeConsole));
            }

            Assert.That(finished, Is.Not.Empty);
        });
    }

    /// <summary>
    /// Every experiment can be finished with real objects, and every discipline has one.
    /// </summary>
    [Test]
    public async Task EveryExperimentHasObjects()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var whitelist = SEntMan.System<EntityWhitelistSystem>();
            var experiments = SProtoMan.EnumeratePrototypes<ResearchExperimentPrototype>().ToList();
            Assert.That(experiments.Select(e => e.Discipline.Id).Distinct(),
                Is.EquivalentTo(SProtoMan.EnumeratePrototypes<TechDisciplinePrototype>().Select(d => d.ID)));

            foreach (var experiment in experiments)
            {
                Assert.That(Samples[experiment.ID], Has.Length.EqualTo(experiment.Amount));
                foreach (var sample in Samples[experiment.ID])
                {
                    var entity = SEntMan.SpawnAtPosition(sample, map.GridCoords);
                    Assert.That(whitelist.IsWhitelistPass(experiment.Whitelist, entity), $"{sample} does not fit {experiment.ID}.");
                    SEntMan.DeleteEntity(entity);
                }
            }
        });
    }

    private (EntityUid Server, EntityUid TreeConsole, EntityUid Console) Spawn(EntityCoordinates coordinates)
    {
        // Other tests reuse this server and leave trees with fewer starting technologies.
        SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent());
        return (SEntMan.SpawnAtPosition(ServerProto, coordinates),
            SEntMan.SpawnAtPosition(TreeConsoleProto, coordinates),
            SEntMan.SpawnAtPosition(ConsoleProto, coordinates));
    }

    private void ScanArsenal(EntityUid server, EntityUid console, EntityCoordinates coordinates)
    {
        foreach (var proto in Samples[GetArsenal(console)!.Experiment])
        {
            Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(proto, coordinates), server), $"{proto} did not count.");
        }
    }

    private int? GetShownCost(EntityUid console, TechnologyPrototype technology, ResearchTreeMode mode)
    {
        var ui = SEntMan.System<UserInterfaceSystem>();
        if (mode == ResearchTreeMode.Disabled)
        {
            Assert.That(ui.TryGetUiState<ResearchConsoleBoundInterfaceState>(console, ResearchConsoleUiKey.Key, out var cards));
            return cards!.DiscountedCosts.GetValueOrDefault(technology.ID, technology.Cost);
        }

        Assert.That(ui.TryGetUiState<ResearchTreeBoundInterfaceState>(console, ResearchConsoleUiKey.Key, out var tree));
        return tree!.Nodes.Single(n => n.Technology?.Id == technology.ID).Cost;
    }

    private ResearchExperimentEntry[] GetEntries(EntityUid console)
    {
        Assert.That(SEntMan.System<UserInterfaceSystem>()
            .TryGetUiState<ResearchExperimentBoundInterfaceState>(console, ResearchExperimentConsoleUiKey.Key, out var state));
        return state!.Experiments;
    }

    private ResearchExperimentEntry GetArsenal(EntityUid console)
    {
        return GetEntries(console).SingleOrDefault(e => SProtoMan.Index(e.Experiment).Discipline == Arsenal);
    }
}
