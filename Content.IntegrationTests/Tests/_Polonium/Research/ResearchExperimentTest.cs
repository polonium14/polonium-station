using System;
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
using Content.Shared.Tag;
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

    private static readonly EntProtoId ScannerProto = "ExperimentScanner";
    private static readonly EntProtoId HumanProto = "MobHuman";
    private static readonly EntProtoId VoxProto = "MobVox";
    private static readonly EntProtoId HumanCorpseProto = "SalvageHumanCorpse";
    private static readonly EntProtoId SupermatterProto = "Supermatter";
    private static readonly EntProtoId TableProto = "Table";
    private static readonly ProtoId<ResearchExperimentPrototype> Guns = "Guns";
    private static readonly ProtoId<ResearchExperimentPrototype> SecurityGear = "SecurityGear";
    private const int PlentyOfPoints = 10_000_000;
    private const int MaxAttempts = 100; // Experiments are random, so some tests try servers until one has what they need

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
            Assert.That(Experiments.TryScan(server, SpawnSamples(arsenal.Experiment, map.GridCoords)[0], server));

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
            var target = SpawnSamples(GetArsenal(console)!.Experiment, map.GridCoords)[0];

            for (var i = 0; i < 2; i++)
            {
                var scan = new BeforeRangedInteractEvent(scanner, scanner, target, map.GridCoords, true);
                SEntMan.EventBus.RaiseLocalEvent(scanner, scan);

                Assert.That(scan.Handled, "The object can still react to the scanner.");
                Assert.That(GetArsenal(console)!.Progress, Is.EqualTo(1));
            }
        });
    }

    /// <summary>
    /// A supermatter destroys items that touch it, and a rejected scan must not count as touching.
    /// </summary>
    [Test]
    public async Task SupermatterDoesNotDestroyScanner()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            for (var i = 0; i < MaxAttempts; i++)
            {
                var spawned = Spawn(map.GridCoords);
                if (GetEntries(spawned.Console).All(e => e.Experiment != "PowerSources"))
                {
                    Delete(spawned);
                    continue;
                }

                var user = SEntMan.SpawnAtPosition(HumanProto, map.GridCoords);
                var scanner = SEntMan.SpawnAtPosition(ScannerProto, map.GridCoords);
                var supermatter = SEntMan.SpawnAtPosition(SupermatterProto, map.GridCoords);
                Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(user, scanner));

                for (var click = 0; click < 2; click++)
                {
                    var interaction = SEntMan.System<SharedInteractionSystem>();
                    if (!interaction.RangedInteractDoBefore(user, scanner, supermatter, map.GridCoords, true))
                        interaction.InteractUsing(user, scanner, supermatter, map.GridCoords);

                    Assert.That(GetEntries(spawned.Console).Single(e => e.Experiment == "PowerSources").Progress, Is.EqualTo(1));
                    Assert.That(SEntMan.IsQueuedForDeletion(scanner), Is.False, "The supermatter destroyed the scanner.");
                }

                // It would destroy everything around it in the next tick
                SEntMan.DeleteEntity(supermatter);
                return;
            }

            Assert.Fail("No server asked for power sources.");
        });
    }

    [Test]
    public async Task ObjectsAndKindsCountOnce()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            for (var i = 0; i < MaxAttempts; i++)
            {
                var spawned = Spawn(map.GridCoords);
                var (server, _, console) = spawned;
                var experiment = GetArsenal(console)!.Experiment;
                var samples = SpawnSamples(experiment, map.GridCoords);
                var first = samples[0];
                var sameKind = SEntMan.SpawnAtPosition(SEntMan.GetComponent<MetaDataComponent>(first).EntityPrototype!.ID, map.GridCoords);

                Assert.That(Experiments.TryScan(server, first, server));
                Assert.That(Experiments.TryScan(server, first, server), Is.False);
                Assert.That(Experiments.TryScan(server, sameKind, server), Is.False);
                Assert.That(GetArsenal(console)!.Progress, Is.EqualTo(1));

                foreach (var sample in samples.Skip(1))
                {
                    Assert.That(Experiments.TryScan(server, sample, server));
                }

                Assert.That(GetArsenal(console)!.Experiment, Is.Not.EqualTo(experiment), "The same experiment came twice in a row.");
                ScanArsenal(server, console, map.GridCoords);

                if (GetArsenal(console)?.Experiment != experiment)
                {
                    Delete(spawned);
                    continue;
                }

                Assert.That(Experiments.TryScan(server, first, server), Is.False, "An object counted in two experiments.");
                Assert.That(Experiments.TryScan(server, sameKind, server), "A new object of a known kind did not count in the next experiment.");
                return;
            }

            Assert.Fail("The first experiment never came back.");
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
            for (var i = 0; i < MaxAttempts; i++)
            {
                var spawned = Spawn(map.GridCoords);
                var (server, _, console) = spawned;
                var experiment = GetArsenal(console)!.Experiment;
                var first = SpawnSamples(experiment, map.GridCoords)[0];
                Assert.That(Experiments.TryScan(server, first, server));

                // An empty database supports no disciplines, so an outdated card must not keep the experiment.
                var technology = GetArsenal(console)!.Technology;
                SEntMan.RemoveComponent<TechnologyDatabaseComponent>(server);
#pragma warning disable RA0002 // Nothing else can leave an outdated card
                SEntMan.AddComponent<TechnologyDatabaseComponent>(server).CurrentTechnologyCards.Add(technology);
#pragma warning restore RA0002
                Experiments.Refresh(server);
                Assert.That(GetEntries(console), Is.Empty);

                SEntMan.AddComponents(server, new ComponentRegistry { ["TechnologyDatabase"] = SProtoMan.Index(ServerProto).Components["TechnologyDatabase"] });
                Experiments.Refresh(server);

                // It cannot come twice in a row, so finish another one first.
                ScanArsenal(server, console, map.GridCoords);
                if (GetArsenal(console)?.Experiment != experiment)
                {
                    Delete(spawned);
                    continue;
                }

                Assert.That(Experiments.TryScan(server, first, server), "An object of the dropped experiment did not count again.");
                return;
            }

            Assert.Fail("The dropped experiment never came back.");
        });
    }

    /// <summary>
    /// The message about a useless scan must not count as touching the object, or stop the scanner from being put away.
    /// </summary>
    [Test]
    public async Task UselessScanOnlyShowsMessage()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var interaction = SEntMan.System<SharedInteractionSystem>();
            var hands = SEntMan.System<SharedHandsSystem>();
            var user = SEntMan.SpawnAtPosition(HumanProto, map.GridCoords);
            var scanner = SEntMan.SpawnAtPosition(ScannerProto, map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(user, scanner));

            var (_, _, console) = Spawn(map.GridCoords);
            Assert.That(interaction.InteractDoAfter(user, scanner, console, map.GridCoords, true), Is.False, "A useless scan leaves fingerprints.");

            var table = SEntMan.SpawnAtPosition(TableProto, map.GridCoords);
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
            for (var i = 0; i < MaxAttempts; i++)
            {
                var spawned = Spawn(map.GridCoords);
                var (server, _, console) = spawned;
                if (GetEntries(console).Any(e => e.Experiment == "Species"))
                {
                    Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(HumanProto, map.GridCoords), server));
                    Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(HumanCorpseProto, map.GridCoords), server), Is.False, "Two humans counted as two species.");
                    Assert.That(Experiments.TryScan(server, SEntMan.SpawnAtPosition(VoxProto, map.GridCoords), server));
                    return;
                }

                Delete(spawned);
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
            var experiments = SProtoMan.EnumeratePrototypes<ResearchExperimentPrototype>().ToList();
            Assert.That(experiments.Select(e => e.Discipline.Id).Distinct(),
                Is.EquivalentTo(SProtoMan.EnumeratePrototypes<TechDisciplinePrototype>().Select(d => d.ID)));

            foreach (var experiment in experiments)
            {
                foreach (var sample in SpawnSamples(experiment.ID, map.GridCoords))
                {
                    SEntMan.DeleteEntity(sample);
                }
            }
        });
    }

    /// <summary>
    /// Toys and crafted gear are too easy to get, and all handcuffs are one kind.
    /// </summary>
    [Test]
    public async Task EasyObjectsDoNotCount()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var guns = SProtoMan.Index(Guns);
            var gear = SProtoMan.Index(SecurityGear);
            Assert.Multiple(() =>
            {
                Assert.That(Fits(guns, "WeaponWaterPistol"), Is.False);
                Assert.That(Fits(guns, "WeaponDisablerPractice"), Is.False);
                Assert.That(Fits(guns, "WeaponDisabler"), "The real disabler inherits from the practice one, but has to count.");
                Assert.That(Fits(gear, "Stunprod"), Is.False);
                Assert.That(Fits(gear, "Cablecuffs"), Is.False);
                Assert.That(Kind(gear, "Zipties"), Is.EqualTo(Kind(gear, "Handcuffs")));
                Assert.That(Kind(gear, "Stunbaton"), Is.Not.EqualTo(Kind(gear, "Handcuffs")));
            });

            bool Fits(ResearchExperimentPrototype experiment, EntProtoId proto)
            {
                return Experiments.Fits(experiment, SEntMan.SpawnAtPosition(proto, map.GridCoords));
            }

            string Kind(ResearchExperimentPrototype experiment, EntProtoId proto)
            {
                return Experiments.GetKind(experiment, SEntMan.SpawnAtPosition(proto, map.GridCoords));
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
        foreach (var sample in SpawnSamples(GetArsenal(console)!.Experiment, coordinates))
        {
            Assert.That(Experiments.TryScan(server, sample, server), $"{SEntMan.ToPrettyString(sample)} did not count.");
        }
    }

    private void Delete((EntityUid Server, EntityUid TreeConsole, EntityUid Console) spawned)
    {
        SEntMan.DeleteEntity(spawned.Console);
        SEntMan.DeleteEntity(spawned.TreeConsole);
        SEntMan.DeleteEntity(spawned.Server);
    }

    /// <summary>
    /// Spawns enough objects of different kinds to finish an experiment. Finds them by its whitelist, so new experiments need no changes here.
    /// </summary>
    private List<EntityUid> SpawnSamples(ProtoId<ResearchExperimentPrototype> id, EntityCoordinates coordinates)
    {
        var experiment = SProtoMan.Index(id);
        var kinds = new HashSet<string>();
        var samples = new List<EntityUid>();
        foreach (var proto in SProtoMan.EnumeratePrototypes<EntityPrototype>().OrderBy(p => p.ID, StringComparer.Ordinal))
        {
            if (samples.Count == experiment.Amount)
                break;

            if (proto.Abstract || proto.HideSpawnMenu || Pair.IsTestPrototype(proto) || !MayFit(proto, experiment.Whitelist))
                continue;

            var sample = SEntMan.SpawnAtPosition(proto.ID, coordinates);
            if (Experiments.Fits(experiment, sample) && kinds.Add(Experiments.GetKind(experiment, sample)))
                samples.Add(sample);
            else
                SEntMan.DeleteEntity(sample);
        }

        Assert.That(samples, Has.Count.EqualTo(experiment.Amount), $"Not enough different objects fit the experiment {id}.");
        return samples;
    }

    /// <summary>
    /// Checks a whitelist without spawning, because spawning every prototype would take too long.
    /// </summary>
    private bool MayFit(EntityPrototype proto, EntityWhitelist whitelist)
    {
        var tagSystem = SEntMan.System<TagSystem>();
        proto.TryGetComponent<TagComponent>(out var tags, SEntMan.ComponentFactory);
        var checks = (whitelist.Components ?? []).Select(c => proto.Components.ContainsKey(c))
            .Concat((whitelist.Tags ?? []).Select(t => tags != null && tagSystem.HasTag(tags, t)));
        return whitelist.Sizes != null || (whitelist.RequireAll ? checks.All(c => c) : checks.Any(c => c));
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
