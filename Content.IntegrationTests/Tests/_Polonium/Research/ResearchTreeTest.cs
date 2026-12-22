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
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests._Polonium.Research;

[TestFixture]
[TestOf(typeof(ResearchTreeSystem))]
public sealed class ResearchTreeTest : GameTest
{
    private static readonly EntProtoId ServerProto = "ResearchAndDevelopmentServer";
    private static readonly EntProtoId VisibleConsole = "ComputerResearchAndDevelopment";
    private static readonly EntProtoId HiddenConsole = "ComputerResearchAndDevelopmentHidden";

    private const int SeedsToTest = 500;
    private const int PlentyOfPoints = 10_000_000;

    /// <summary>
    /// With the real technologies and default settings, every random tree is complete, keeps to the rules and can be researched fully.
    /// </summary>
    [Test]
    public async Task EveryTreeCanBeCompleted()
    {
        await Server.WaitAssertion(() =>
        {
            var technologies = SProtoMan.EnumeratePrototypes<TechnologyPrototype>().Where(t => !t.Hidden).ToList();
            var starters = CCVars.ResearchTreeStarters.DefaultValue;
            var maxRequired = CCVars.ResearchTreeMaxRequired.DefaultValue;

            for (var seed = 0; seed < SeedsToTest; seed++)
            {
                var tree = Generate(technologies, seed, starters, maxRequired, out var withinLimit);
                var entries = tree.Entries.ToDictionary(e => e.Technology);

                Assert.That(withinLimit, $"Seed {seed} exceeds the limit.");
                Assert.That(entries.Keys, Is.EquivalentTo(technologies.Select(t => new ProtoId<TechnologyPrototype>(t.ID))));
                Assert.That(tree.Entries.Select(e => e.Position), Is.Unique, $"Seed {seed} has overlapping technologies.");

                foreach (var group in technologies.GroupBy(t => t.Discipline))
                {
                    Assert.That(group.Count(t => entries[t.ID].Prerequisites.Count == 0), Is.EqualTo(starters),
                        $"Seed {seed} has a wrong number of starters in {group.Key}.");
                }

                foreach (var technology in technologies)
                {
                    var entry = entries[technology.ID];
                    Assert.That(entry.Prerequisites, Is.SupersetOf(technology.TechnologyPrerequisites),
                        $"Seed {seed} lost a fixed prerequisite of {technology.ID}.");

                    foreach (var id in entry.Prerequisites)
                    {
                        var prerequisite = SProtoMan.Index(id);
                        Assert.That(prerequisite.Discipline, Is.EqualTo(technology.Discipline));
                        Assert.That(prerequisite.Tier, Is.LessThanOrEqualTo(technology.Tier));
                        Assert.That(entries[id].Position.Y, Is.LessThan(entry.Position.Y),
                            $"Seed {seed} places {technology.ID} above {id}.");
                    }

                    // Positions strictly increase along links, so this always ends.
                    var required = new HashSet<ProtoId<TechnologyPrototype>>();
                    CollectRequired(technology.ID);
                    Assert.That(required, Has.Count.LessThanOrEqualTo(maxRequired), $"Seed {seed} buries {technology.ID}.");

                    void CollectRequired(ProtoId<TechnologyPrototype> id)
                    {
                        foreach (var prerequisite in entries[id].Prerequisites)
                        {
                            if (required.Add(prerequisite))
                                CollectRequired(prerequisite);
                        }
                    }
                }
            }
        });
    }

    [Test]
    public async Task SeedDecidesTree()
    {
        await Server.WaitAssertion(() =>
        {
            var technologies = SProtoMan.EnumeratePrototypes<TechnologyPrototype>().ToList();
            var reversed = Enumerable.Reverse(technologies);

            Assert.That(Describe(Generate(technologies, 1, 3, 6, out _)), Is.EqualTo(Describe(Generate(reversed, 1, 3, 6, out _))));
            Assert.That(Describe(Generate(technologies, 1, 3, 6, out _)), Is.Not.EqualTo(Describe(Generate(technologies, 2, 3, 6, out _))));
        });
    }

    /// <summary>
    /// A limit that cannot be kept still gives a complete tree and is reported.
    /// </summary>
    [Test]
    public async Task ImpossibleLimitIsReported()
    {
        await Server.WaitAssertion(() =>
        {
            var technologies = SProtoMan.EnumeratePrototypes<TechnologyPrototype>().Where(t => !t.Hidden).ToList();
            var tree = Generate(technologies, 1, 0, 0, out var withinLimit);

            Assert.That(withinLimit, Is.False);
            Assert.That(tree.Entries, Has.Count.EqualTo(technologies.Count));
        });
    }

    /// <summary>
    /// Buying whatever a console offers researches a whole discipline, and nothing can be bought before the console offers it.
    /// </summary>
    [Test]
    public async Task ConsoleOffersExactlyWhatCanBeBought()
    {
        var map = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var research = SEntMan.System<ResearchSystem>();
            var server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            var console = SEntMan.SpawnAtPosition(VisibleConsole, map.GridCoords);

            var state = GetState(console);
            Assert.That(state.Nodes.Select(n => n.Status), Does.Not.Contain(ResearchTreeStatus.Available), "Technologies are free.");
            Assert.That(state.Nodes.Select(n => n.Status), Does.Contain(ResearchTreeStatus.TooExpensive));

            research.ModifyServerPoints(server, PlentyOfPoints);
            var main = SProtoMan.EnumeratePrototypes<TechDisciplinePrototype>().First();

            while (true)
            {
                state = GetState(console);
                Assert.Multiple(() =>
                {
                    foreach (var node in state.Nodes)
                    {
                        Assert.That(research.CanServerUnlockTechnology(console, SProtoMan.Index(node.Technology!.Value)),
                            Is.EqualTo(node.Status == ResearchTreeStatus.Available),
                            $"{node.Technology} is shown as {node.Status}.");
                    }
                });

                var next = state.Nodes.FirstOrDefault(n => n.Status == ResearchTreeStatus.Available && n.Discipline == main.ID);
                if (next == null)
                    break;

                Assert.That(research.UnlockTechnology(console, next.Technology!.Value, console));
            }

            Assert.That(state.Nodes.Where(n => n.Discipline == main.ID).Select(n => n.Status), Is.All.EqualTo(ResearchTreeStatus.Researched));
            Assert.That(state.MainDiscipline?.Id, Is.EqualTo(main.ID));
            Assert.That(state.Nodes.Where(n => n.Discipline != main.ID && n.Tier >= main.LockoutTier).Select(n => n.Status),
                Is.All.EqualTo(ResearchTreeStatus.DisciplineLocked));
        });
    }

    /// <summary>
    /// The hidden console never sends technologies that research does not lead to yet, and reveals them once it does.
    /// </summary>
    [Test]
    public async Task HiddenConsoleRevealsStepByStep()
    {
        var map = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var research = SEntMan.System<ResearchSystem>();
            var tree = SEntMan.System<ResearchTreeSystem>().GetTree();
            var server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            var visible = SEntMan.SpawnAtPosition(VisibleConsole, map.GridCoords);
            var hidden = SEntMan.SpawnAtPosition(HiddenConsole, map.GridCoords);
            research.ModifyServerPoints(server, PlentyOfPoints);

            CheckRevealed();

            var bought = tree.Entries.First(e => e.Prerequisites.Count == 0
                                                 && tree.Entries.Any(o => o.Prerequisites.Contains(e.Technology))).Technology;
            Assert.That(research.UnlockTechnology(hidden, bought, hidden));
            CheckRevealed();

            void CheckRevealed()
            {
                var unlocked = SEntMan.GetComponent<TechnologyDatabaseComponent>(server).UnlockedTechnologies;
                var visibleState = GetState(visible);
                var hiddenState = GetState(hidden);
                Assert.That(visibleState.Nodes, Has.Length.EqualTo(tree.Entries.Count));
                Assert.That(hiddenState.Nodes, Has.Length.EqualTo(tree.Entries.Count));

                Assert.Multiple(() =>
                {
                    for (var i = 0; i < tree.Entries.Count; i++)
                    {
                        var entry = tree.Entries[i];
                        var revealed = entry.Prerequisites.Count == 0 || entry.Prerequisites.Any(unlocked.Contains);

                        Assert.That(visibleState.Nodes[i].Technology, Is.EqualTo(entry.Technology));
                        Assert.That(hiddenState.Nodes[i].Technology.HasValue, Is.EqualTo(revealed), $"{entry.Technology}");
                        Assert.That(hiddenState.Nodes[i].Status == ResearchTreeStatus.Unknown, Is.EqualTo(!revealed));
                    }

                    // This list is networked to everyone near the console.
                    Assert.That(SEntMan.GetComponent<TechnologyDatabaseComponent>(hidden).CurrentTechnologyCards, Is.Empty);
                });
            }
        });
    }

    [Test]
    public async Task VisibilitySettingOverridesConsoles()
    {
        var map = await Pair.CreateTestMap();
        await OverrideCVar(Side.Server, CCVars.ResearchTreeVisibility, "hidden");
        await Server.WaitAssertion(() => Assert.That(HidesAnything(VisibleConsole, map.GridCoords)));

        await OverrideCVar(Side.Server, CCVars.ResearchTreeVisibility, "visible");
        await Server.WaitAssertion(() => Assert.That(HidesAnything(HiddenConsole, map.GridCoords), Is.False));
    }

    [Test]
    public async Task NewRoundGetsNewTree()
    {
        await Server.WaitAssertion(() =>
        {
            var system = SEntMan.System<ResearchTreeSystem>();
            var tree = system.GetTree();
            Assert.That(system.GetTree(), Is.SameAs(tree));

            SEntMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent());
            Assert.That(Describe(system.GetTree()), Is.Not.EqualTo(Describe(tree)));
        });
    }

    private bool HidesAnything(EntProtoId consoleId, EntityCoordinates coordinates)
    {
        var server = SEntMan.SpawnAtPosition(ServerProto, coordinates);
        var console = SEntMan.SpawnAtPosition(consoleId, coordinates);
        var result = GetState(console).Nodes.Any(n => n.Technology == null);
        SEntMan.DeleteEntity(console);
        SEntMan.DeleteEntity(server);
        return result;
    }

    /// <summary>
    /// The state that is really sent to clients.
    /// </summary>
    private ResearchTreeBoundInterfaceState GetState(EntityUid console)
    {
        // Points only refresh open consoles, so do what opening one does.
        SEntMan.System<ResearchSystem>().SyncClientWithServer(console);
        Assert.That(SEntMan.System<UserInterfaceSystem>()
            .TryGetUiState<ResearchTreeBoundInterfaceState>(console, ResearchConsoleUiKey.Key, out var state));
        return state!;
    }

    private static ResearchTree Generate(
        IEnumerable<TechnologyPrototype> technologies,
        int seed,
        int starters,
        int maxRequired,
        out bool withinLimit)
    {
        var random = new RobustRandom();
        random.SetSeed(seed);
        return new ResearchTreeGenerator(random, starters, maxRequired).Generate(technologies, out withinLimit);
    }

    private static string Describe(ResearchTree tree)
    {
        return string.Join('\n', tree.Entries.Select(e => $"{e.Technology} {e.Position} {string.Join(',', e.Prerequisites)}"));
    }
}
