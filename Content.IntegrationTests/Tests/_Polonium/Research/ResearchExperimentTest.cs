using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Research;
using Content.Server.Research.Systems;
using Content.Shared._Polonium.Research;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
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
    private static readonly ProtoId<ResearchExperimentPrototype> Guns = "Guns";
    private static readonly EntProtoId[] GunProtos = ["WeaponPistolMk58", "WeaponRevolverInspector", "WeaponLaserGun"];

    private static readonly Dictionary<string, EntProtoId[]> Samples = new()
    {
        ["Produce"] = ["FoodBanana", "FoodCarrot", "FoodTomato", "FoodCorn", "FoodPotato"],
        ["Mech"] = ["MechRipley"],
        ["Cyborg"] = ["BorgChassisGeneric"],
        ["Guns"] = GunProtos,
        ["Anomalies"] = ["AnomalyPyroclastic", "AnomalyGravity"],
        ["Artifact"] = ["ComplexXenoArtifact"],
    };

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
            var technology = SProtoMan.Index(GetGuns(console)!.Technology);
            var reduced = technology.Cost - GetGuns(console)!.Reward;
            Assert.That(reduced, Is.EqualTo(technology.Cost * 0.7f).Within(1));

            Research.ModifyServerPoints(server, reduced);
            Assert.That(Research.CanServerUnlockTechnology(treeConsole, technology), Is.False, "Discounted before the experiment.");

            ScanAll(server, map.GridCoords, GunProtos);

            Assert.That(Experiments.GetCost(server, technology), Is.EqualTo(reduced));
            Assert.That(GetGuns(console)?.Technology.Id, Is.Not.EqualTo(technology.ID), "The same technology got another experiment.");
            Assert.That(GetShownCost(treeConsole, technology, mode), Is.EqualTo(reduced), "The research console shows an old price.");

            Assert.That(Research.UnlockTechnology(treeConsole, technology, treeConsole));
            Assert.That(SEntMan.GetComponent<ResearchServerComponent>(server).Points, Is.Zero);
        });
    }

    /// <summary>
    /// Without the tree, a discount only helps right away if the technology is on a card.
    /// </summary>
    [Test]
    public async Task ExperimentsPreferCards()
    {
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Disabled);
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, _, console) = Spawn(map.GridCoords);
            var cards = SEntMan.GetComponent<TechnologyDatabaseComponent>(server).CurrentTechnologyCards;
            Assert.That(GetEntries(console), Is.Not.Empty);
            Assert.That(GetEntries(console).Select(e => e.Technology.Id), Is.SubsetOf(cards));
        });
    }

    /// <summary>
    /// A ninja can steal a researched technology before its experiment is finished.
    /// </summary>
    [Test]
    public async Task StolenTechnologyIsDiscountedAgain()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            var technology = SProtoMan.Index(GetGuns(console)!.Technology);
            Research.ModifyServerPoints(server, technology.Cost);
            Assert.That(Research.UnlockTechnology(treeConsole, technology, treeConsole));
            Assert.That(GetGuns(console)!.Refund);

            Assert.That(Research.TryRemoveTechnology((server, SEntMan.GetComponent<TechnologyDatabaseComponent>(server)), technology));
            Assert.That(GetGuns(console)!.Refund, Is.False, "The experiment console still shows the stolen technology as researched.");
        });
    }

    [Test]
    public async Task LateExperimentPaysBack()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, treeConsole, console) = Spawn(map.GridCoords);
            var entry = GetGuns(console)!;
            var technology = SProtoMan.Index(entry.Technology);
            Research.ModifyServerPoints(server, technology.Cost);
            Assert.That(Research.UnlockTechnology(treeConsole, technology, treeConsole));

            Assert.That(GetGuns(console)!.Technology, Is.EqualTo(entry.Technology), "Buying the technology lost the experiment.");
            Assert.That(GetGuns(console)!.Refund);

            ScanAll(server, map.GridCoords, GunProtos);
            Assert.That(SEntMan.GetComponent<ResearchServerComponent>(server).Points, Is.EqualTo(entry.Reward));
            Assert.That(Experiments.GetCost(server, technology), Is.EqualTo(technology.Cost), "Paid back and discounted.");
        });
    }

    [Test]
    public async Task ObjectsAndKindsCountOnce()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var (server, _, console) = Spawn(map.GridCoords);
            var first = SEntMan.SpawnAtPosition(GunProtos[0], map.GridCoords);
            var sameKind = SEntMan.SpawnAtPosition(GunProtos[0], map.GridCoords);
            var others = GunProtos.Skip(1).Select(p => SEntMan.SpawnAtPosition(p, map.GridCoords)).ToList();

            Assert.That(Experiments.TryScan(server, first, server));
            Assert.That(Experiments.TryScan(server, first, server), Is.False);
            Assert.That(Experiments.TryScan(server, sameKind, server), Is.False);
            Assert.That(GetGuns(console)!.Progress, Is.EqualTo(1));

            foreach (var gun in others)
            {
                Assert.That(Experiments.TryScan(server, gun, server));
            }

            Assert.That(GetGuns(console)!.Progress, Is.Zero, "No new experiment.");
            Assert.That(Experiments.TryScan(server, first, server), Is.False, "An object counted in two experiments.");
            Assert.That(Experiments.TryScan(server, sameKind, server), "A new object of a known kind did not count in the next experiment.");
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

                if (GetGuns(console) is { } guns)
                {
                    ScanAll(server, map.GridCoords, GunProtos);
                    finished.Add(guns.Technology);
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

    private void ScanAll(EntityUid server, EntityCoordinates coordinates, EntProtoId[] protos)
    {
        foreach (var proto in protos)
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

    private ResearchExperimentEntry GetGuns(EntityUid console)
    {
        return GetEntries(console).SingleOrDefault(e => e.Experiment == Guns);
    }
}
