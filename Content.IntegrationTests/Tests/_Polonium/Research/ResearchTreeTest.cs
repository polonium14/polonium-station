using System;
using System.Collections.Generic;
using System.Linq;
using Content.Client._Polonium.Research.UI;
using Content.Client._Goobstation.Research.UI;
using Content.Client.Research.UI;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Research;
using Content.Server.Research.Systems;
using Content.Shared._Polonium.Research;
using Content.Shared.Access.Components;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.UserInterface;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;

namespace Content.IntegrationTests.Tests._Polonium.Research;

[TestFixture]
[TestOf(typeof(ResearchTreeSystem))]
public sealed class ResearchTreeTest : GameTest
{
    private static readonly EntProtoId ServerProto = "ResearchAndDevelopmentServer";
    private static readonly EntProtoId ConsoleProto = "ComputerResearchAndDevelopment";

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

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

                foreach (var key in ResearchTreeGenerator.KeyTechnologies)
                {
                    Assert.That(entries[key].Prerequisites, Is.Empty, $"Seed {seed} hides {key} behind other technologies.");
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
    /// The fallback for limits that cannot be kept works for every tree, also if everything hangs from one technology.
    /// </summary>
    [Test]
    public async Task FallbackTreeIsAlwaysComplete()
    {
        await Server.WaitAssertion(() =>
        {
            var technologies = SProtoMan.EnumeratePrototypes<TechnologyPrototype>().Where(t => !t.Hidden).ToList();
            for (var seed = 0; seed < SeedsToTest; seed++)
            {
                var tree = Generate(technologies, seed, 1, 1, out var withinLimit);
                Assert.That(withinLimit, Is.False);
                Assert.That(tree.Entries, Has.Count.EqualTo(technologies.Count));
            }
        });
    }

    /// <summary>
    /// The window opens only once there is a state, and without a server it is still needed to select one.
    /// </summary>
    [Test]
    public async Task ConsoleWithoutServerHasState()
    {
        var map = await Pair.CreateTestMap();
        EntityUid console = default;

        await Server.WaitAssertion(() =>
        {
            console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);
            SEntMan.EventBus.RaiseLocalEvent(console, new BeforeActivatableUIOpenEvent(console));
            Assert.That(SEntMan.System<UserInterfaceSystem>()
                .TryGetUiState<ResearchConsoleBoundInterfaceState>(console, ResearchConsoleUiKey.Key, out _));
        });

        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Visible);
        await Server.WaitAssertion(() => Assert.That(GetSentState(console).Nodes, Is.Empty));
    }

    /// <summary>
    /// Buying whatever a console offers researches a whole discipline, and nothing can be bought before the console offers it.
    /// </summary>
    [Test]
    public async Task ConsoleOffersExactlyWhatCanBeBought()
    {
        var map = await Pair.CreateTestMap();
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Visible);

        await Server.WaitAssertion(() =>
        {
            var research = SEntMan.System<ResearchSystem>();
            var server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            var console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);

            var state = GetState(console);
            Assert.That(state.Nodes.Select(n => n.Status), Does.Contain(ResearchTreeStatus.Available));
            Assert.That(state.Nodes.Any(n => research.CanServerUnlockTechnology(console, SProtoMan.Index(n.Technology!.Value))), Is.False,
                "Technologies are free.");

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
    /// A hidden tree never sends technologies that research does not lead to yet, and reveals them once it does.
    /// The top tier is an exception if the mode says so.
    /// </summary>
    [Test]
    public async Task HiddenTreeRevealsStepByStep(
        [Values(ResearchTreeMode.Hidden, ResearchTreeMode.HiddenExceptTopTier)] ResearchTreeMode mode)
    {
        var map = await Pair.CreateTestMap();
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) mode);

        await Server.WaitAssertion(() =>
        {
            var research = SEntMan.System<ResearchSystem>();
            var tree = SEntMan.System<ResearchTreeSystem>().GetTree();
            var server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            var console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);
            research.ModifyServerPoints(server, PlentyOfPoints);

            CheckRevealed();

            var bought = tree.Entries.First(e => e.Prerequisites.Count == 0
                                                 && tree.Entries.Any(o => o.Prerequisites.Contains(e.Technology))).Technology;
            Assert.That(research.UnlockTechnology(console, bought, console));
            CheckRevealed();

            void CheckRevealed()
            {
                var unlocked = SEntMan.GetComponent<TechnologyDatabaseComponent>(server).UnlockedTechnologies;
                var state = GetState(console);
                Assert.That(state.Nodes, Has.Length.EqualTo(tree.Entries.Count));

                Assert.Multiple(() =>
                {
                    for (var i = 0; i < tree.Entries.Count; i++)
                    {
                        var entry = tree.Entries[i];
                        var technology = SProtoMan.Index(entry.Technology);
                        var alwaysShown = mode == ResearchTreeMode.HiddenExceptTopTier
                                          && technology.Tier >= SProtoMan.Index(technology.Discipline).LockoutTier;
                        var revealed = alwaysShown || entry.Prerequisites.Count == 0 || entry.Prerequisites.Any(unlocked.Contains);

                        Assert.That(state.Nodes[i].Technology, Is.EqualTo(revealed ? (ProtoId<TechnologyPrototype>?) entry.Technology : null));
                        Assert.That(state.Nodes[i].Status == ResearchTreeStatus.Unknown, Is.EqualTo(!revealed));
                    }

                    // This list is networked to everyone near the console.
                    Assert.That(SEntMan.GetComponent<TechnologyDatabaseComponent>(console).CurrentTechnologyCards, Is.Empty);
                });
            }
        });
    }

    /// <summary>
    /// Changing the setting updates consoles that already exist, without anyone opening them.
    /// </summary>
    [Test]
    public async Task HidingCanBeSwitchedDuringRound()
    {
        var map = await Pair.CreateTestMap();
        EntityUid console = default;

        await Server.WaitAssertion(() =>
        {
            SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);
        });

        foreach (var mode in new[] { ResearchTreeMode.Visible, ResearchTreeMode.Hidden, ResearchTreeMode.HiddenExceptTopTier, ResearchTreeMode.Visible })
        {
            await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) mode);
            await Server.WaitAssertion(() => Assert.That(HidesAnything(GetSentState(console)), Is.EqualTo(mode != ResearchTreeMode.Visible)));
        }

        static bool HidesAnything(ResearchTreeBoundInterfaceState state) => state.Nodes.Any(n => n.Technology == null);
    }

    /// <summary>
    /// A technology can be linked to the tier below only through a fixed prerequisite in its own tier.
    /// </summary>
    [Test]
    public async Task FixedPrerequisiteInOnlySmallTier()
    {
        await Server.WaitAssertion(() =>
        {
            var technologies = new[] { MakeTechnology("A", 1), MakeTechnology("B", 2), MakeTechnology("C", 2, "B") };
            var tree = Generate(technologies, 1, 3, 6, out var withinLimit);

            Assert.That(withinLimit);
            Assert.That(tree.Entries.Single(e => e.Technology == "B").Prerequisites.Select(p => p.Id), Is.EqualTo(new[] { "A" }));
            Assert.That(tree.Entries.Single(e => e.Technology == "C").Prerequisites.Select(p => p.Id), Is.EqualTo(new[] { "B" }));
        });

        TechnologyPrototype MakeTechnology(string id, int tier, params string[] prerequisites)
        {
            var node = new MappingDataNode
            {
                { "id", id },
                { "name", "research-tree-unknown-technology" },
                { "icon", "/Textures/error.rsi/error.png" },
                { "discipline", "Industrial" },
                { "tier", tier.ToString() },
                { "technologyPrerequisites", new SequenceDataNode(prerequisites) },
            };
            return Server.ResolveDependency<ISerializationManager>().Read<TechnologyPrototype>(node, notNullableOverride: true);
        }
    }

    /// <summary>
    /// Reloading technologies keeps the round's tree if nothing that matters changed, and consoles show the new one if it did.
    /// </summary>
    [Test]
    public async Task ReloadedTechnologiesReachConsoles()
    {
        var map = await Pair.CreateTestMap();
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Visible);
        EntityUid console = default;

        await Server.WaitAssertion(() =>
        {
            SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);

            var before = Describe(SEntMan.System<ResearchTreeSystem>().GetTree());
            Reload();
            Assert.That(Describe(SEntMan.System<ResearchTreeSystem>().GetTree()), Is.EqualTo(before));
        });

        // Stands in for changed technologies, because it also changes the tree.
        await OverrideCVar(Side.Server, CCVars.ResearchTreeStarters, 1);
        await Server.WaitAssertion(() =>
        {
            var before = GetSentState(console).Nodes.Count(n => n.Prerequisites.Length == 0);
            Reload();
            var after = GetSentState(console).Nodes.Count(n => n.Prerequisites.Length == 0);
            Assert.That(after, Is.LessThan(before));
        });

        void Reload()
        {
            SEntMan.EventBus.RaiseEvent(EventSource.Local,
                new PrototypesReloadedEventArgs([typeof(TechnologyPrototype)], new Dictionary<Type, PrototypesReloadedEventArgs.PrototypeChangeSet>()));
        }
    }

    /// <summary>
    /// The tree is off by default. Then consoles offer random cards, which work without the links of the tree.
    /// </summary>
    [Test]
    public async Task DisabledTreeBringsBackCards()
    {
        var map = await Pair.CreateTestMap();
        EntityUid server = default;
        EntityUid console = default;

        await Server.WaitAssertion(() =>
        {
            server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);
            SEntMan.System<ResearchSystem>().ModifyServerPoints(server, PlentyOfPoints);
            CheckCards();
        });

        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Visible);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetSentState(console).Nodes, Is.Not.Empty);
            Assert.That(SEntMan.GetComponent<TechnologyDatabaseComponent>(console).CurrentTechnologyCards, Is.Empty);
        });

        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Disabled);
        await Server.WaitAssertion(CheckCards);

        void CheckCards()
        {
            var research = SEntMan.System<ResearchSystem>();
            var tree = SEntMan.System<ResearchTreeSystem>().GetTree();
            research.SyncClientWithServer(console);
            Assert.That(SEntMan.System<UserInterfaceSystem>()
                .TryGetUiState<ResearchConsoleBoundInterfaceState>(console, ResearchConsoleUiKey.Key, out _));

            var database = SEntMan.GetComponent<TechnologyDatabaseComponent>(console);
            Assert.That(database.CurrentTechnologyCards, Has.Count.EqualTo(database.SupportedDisciplines.Count));

            // Something that the tree would not allow yet, but the cards could offer.
            var linked = tree.Entries.First(e => e.Prerequisites.Any(p => !research.IsTechnologyUnlocked(console, p))
                                                 && research.IsTechnologyAvailable(database, SProtoMan.Index(e.Technology)));
            Assert.That(research.UnlockTechnology(console, linked.Technology, console));
            Assert.That(database.CurrentTechnologyCards, Does.Not.Contain(linked.Technology.Id));
        }
    }

    /// <summary>
    /// Consoles learn about technologies that a ninja stole, without waiting for new points.
    /// </summary>
    [Test]
    public async Task StolenTechnologyDisappearsFromConsoles()
    {
        var map = await Pair.CreateTestMap();
        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Visible);

        await Server.WaitAssertion(() =>
        {
            var research = SEntMan.System<ResearchSystem>();
            var server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            var console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);
            research.ModifyServerPoints(server, PlentyOfPoints);

            var stolen = GetState(console).Nodes.First(n => n.Status == ResearchTreeStatus.Available).Technology!.Value;
            Assert.That(research.UnlockTechnology(console, stolen, console));
            Assert.That(GetStatus(), Is.EqualTo(ResearchTreeStatus.Researched));

            Assert.That(research.TryRemoveTechnology((server, SEntMan.GetComponent<TechnologyDatabaseComponent>(server)), stolen));
            Assert.That(GetStatus(), Is.EqualTo(ResearchTreeStatus.Available));

            ResearchTreeStatus GetStatus() => GetSentState(console).Nodes.Single(n => n.Technology == stolen).Status;
        });
    }

    /// <summary>
    /// The player gets the window that the setting asks for, income arrives without the whole tree,
    /// and an open window does not write to the console's access log.
    /// </summary>
    [Test]
    public async Task WindowFollowsSettingAndPoints()
    {
        var map = await Pair.CreateTestMap();
        EntityUid server = default;
        EntityUid console = default;
        EntityUid user = default;

        await Server.WaitAssertion(() =>
        {
            server = SEntMan.SpawnAtPosition(ServerProto, map.GridCoords);
            console = SEntMan.SpawnAtPosition(ConsoleProto, map.GridCoords);
            user = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            SEntMan.System<SharedPowerReceiverSystem>().SetNeedsPower(console, false);
            SEntMan.RemoveComponent<AccessReaderComponent>(console);
            SEntMan.AddComponent<AccessReaderComponent>(console); // Lets everyone in, so every check would be logged
            Server.ResolveDependency<ISharedPlayerManager>().SetAttachedEntity(ServerSession!, user);
        });
        await Pair.RunTicksSync(10);

        await Open();
        await Client.WaitAssertion(() =>
        {
            Assert.That(Windows<ResearchConsoleMenu>(), Has.Count.EqualTo(1));
            Assert.That(Windows<ResearchTreeConsoleMenu>(), Is.Empty);
        });

        await OverrideCVar(Side.Server, CCVars.ResearchTreeMode, (int) ResearchTreeMode.Visible);
        await Pair.RunTicksSync(10);
        await Client.WaitAssertion(() => Assert.That(Windows<ResearchConsoleMenu>(), Is.Empty));

        await Open();
        object before = null;
        var logged = 0;
        await Client.WaitAssertion(() =>
        {
            Assert.That(Windows<ResearchConsoleMenu>(), Is.Empty);
            Assert.That(Windows<ResearchTreeConsoleMenu>(), Has.Count.EqualTo(1));
            logged = CEntMan.GetComponent<AccessReaderComponent>(CEntMan.GetEntity(SEntMan.GetNetEntity(console))).AccessLog.Count;
        });

        await Server.WaitAssertion(() =>
        {
            before = GetSentState(console);
            SEntMan.System<ResearchSystem>().ModifyServerPoints(server, 123456);
            Assert.That(GetSentState(console), Is.SameAs(before), "Income sent the whole tree.");
        });
        await Pair.RunTicksSync(90);

        await Client.WaitAssertion(() =>
        {
            Assert.That(Descendants(Windows<ResearchTreeConsoleMenu>().Single()).OfType<RichTextLabel>().Select(l => l.GetMessage()),
                Has.Some.Contains("123456"));
            Assert.That(CEntMan.GetComponent<AccessReaderComponent>(CEntMan.GetEntity(SEntMan.GetNetEntity(console))).AccessLog,
                Has.Count.EqualTo(logged));
        });

        // Nothing about the tree itself changes, but the window shows data of the technologies.
        await Client.WaitAssertion(() =>
        {
            var technology = CProtoMan.EnumeratePrototypes<TechnologyPrototype>().First(t => !t.Hidden);
            var name = technology.Name;
            try
            {
                technology.Name = "research-tree-unknown-technology";
                Assert.That(CEntMan.System<SharedUserInterfaceSystem>().TryGetOpenUi(
                    CEntMan.GetEntity(SEntMan.GetNetEntity(console)), ResearchConsoleUiKey.Key, out var ui));
                ui!.OnProtoReload(new PrototypesReloadedEventArgs([typeof(TechnologyPrototype)],
                    new Dictionary<Type, PrototypesReloadedEventArgs.PrototypeChangeSet>()));
                Assert.That(Descendants(Windows<ResearchTreeConsoleMenu>().Single()).OfType<ResearchTreeButton>().Select(b => b.ToolTip),
                    Has.One.EqualTo(Client.ResolveDependency<ILocalizationManager>().GetString("research-tree-unknown-technology")));
            }
            finally
            {
                technology.Name = name;
            }
        });

        async Task Open()
        {
            await Server.WaitAssertion(() =>
            {
                SEntMan.System<ResearchSystem>().SyncClientWithServer(console);
                Assert.That(SEntMan.System<UserInterfaceSystem>().TryOpenUi(console, ResearchConsoleUiKey.Key, user));
            });
            await Pair.RunTicksSync(10);
        }

        List<T> Windows<T>() where T : Control =>
            Client.ResolveDependency<IUserInterfaceManager>().WindowRoot.Children.OfType<T>().ToList();

        static IEnumerable<Control> Descendants(Control control) => control.Children.SelectMany(c => Descendants(c).Prepend(c));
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

    private ResearchTreeBoundInterfaceState GetState(EntityUid console)
    {
        // Points only refresh open consoles, so do what opening one does.
        SEntMan.System<ResearchSystem>().SyncClientWithServer(console);
        return GetSentState(console);
    }

    /// <summary>
    /// The state that was really sent to clients.
    /// </summary>
    private ResearchTreeBoundInterfaceState GetSentState(EntityUid console)
    {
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
