#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Server.Lathe;
using Content.Server.Lathe.Components;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Ghost;
using Content.Shared.Interaction;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

public sealed class ReplicatorMachineTest : ReplicatorTestBase
{
    private static readonly Vector2i Site = new(10, 10);
    private static readonly Vector2i Side = Site + new Vector2i(3, 0);
    private static readonly ProtoId<LatheRecipePrototype> Duplicate = "ReplisteelDuplicate";
    private static readonly ProtoId<ReplicatorStructurePrototype> Foundry = "ColossusFoundry";

    private EntityUid _replicator;
    private EntityUid _machine;

    private ReplicatorFabricatorState Shown
    {
        get
        {
            SEntMan.System<SharedAppearanceSystem>().TryGetData<ReplicatorFabricatorState>(_machine, ReplicatorFabricatorVisuals.State, out var state);
            return state;
        }
    }

    private async Task SetupMachine(string proto)
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            _replicator = Replicator(Site);
            _machine = Spawn(proto, Side);
            SComp<LatheComponent>(_machine).TimeMultiplier = 0.02f;
            Storage.TryChangeMaterialAmount(_machine, Material, 2000);
        });
        await RunTicksSync(5);
    }

    private void Order(ProtoId<LatheRecipePrototype> recipe, int count = 1)
    {
        SEntMan.EventBus.RaiseLocalEvent(_machine, new LatheQueueRecipeMessage(recipe, count) { Actor = _replicator });
    }

    private void Claim(EntityUid spawner, EntityUid body)
    {
        var ev = new GhostRoleSpawnerUsedEvent(spawner, body);
        SEntMan.EventBus.RaiseLocalEvent(body, ref ev);
        SDeleteNow(spawner);
    }

    [TestCase("ReplicatorNest")]
    [TestCase("ReplicatorFabricator")]
    [TestCase("ReplicatorDuplicator")]
    [TestCase("ReplicatorColossusFoundry")]
    [TestCase("ReplicatorEvolutionChamber")]
    public async Task OnlyReplicatorsOpenTheirMachines(string proto)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var machine = proto == "ReplicatorNest" ? Nest : Spawn(proto, Side);
            foreach (var (user, cancelled) in new[] { (Replicator(Site), false), (Person(Site), true) })
            {
                var attempt = new ActivatableUIOpenAttemptEvent(user, true);
                SEntMan.EventBus.RaiseLocalEvent(machine, attempt);
                Assert.That(attempt.Cancelled, Is.EqualTo(cancelled));
            }

            var vending = Spawn("VendingMachineCola", Side + new Vector2i(2, 0));
            foreach (var (target, cancelled) in new[] { (machine, false), (vending, true) })
            {
                var attempt = new UserOpenActivatableUIAttemptEvent(Replicator(Site), target, true);
                SEntMan.EventBus.RaiseLocalEvent(attempt.User, attempt);
                Assert.That(attempt.Cancelled, Is.EqualTo(cancelled));
            }
        });
    }

    [Test]
    public async Task FabricatorPrintsShellsUpToTheLimit()
    {
        await SetupMachine("ReplicatorFabricator");
        var limit = SComp<ReplicatorHiveComponent>(Nest).MinReplicators;
        await Server.WaitAssertion(() =>
        {
            Assert.That(Shown, Is.EqualTo(ReplicatorFabricatorState.Idle));
            Order("ReplicatorShell", limit);
            Assert.That(SEntMan.HasComponent<LatheProducingComponent>(_machine), Is.False, "The hive already has one member");
            Order("ReplicatorShell", limit - 1);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(Shown, Is.EqualTo(ReplicatorFabricatorState.Working)));
        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Shown, Is.EqualTo(ReplicatorFabricatorState.Ready));
            Assert.That(NestComp.UnclaimedSpawners, Has.Count.EqualTo(limit - 1));
            Assert.That(NestComp.UnclaimedSpawners.Select(shell => DistanceTo(shell, Side)), Is.All.InRange(0.5f, 1.5f), "They come out next to it");
            Order("ReplicatorShell");
            Assert.That(SEntMan.HasComponent<LatheProducingComponent>(_machine), Is.False, "Shells waiting for a mind count too");

            foreach (var shell in NestComp.UnclaimedSpawners.ToArray())
            {
                var body = SSpawnAtPosition("MobReplicator", SComp<TransformComponent>(shell).Coordinates);
                Claim(shell, body);
                Assert.That(SComp<ReplicatorComponent>(body).MyNest, Is.EqualTo(Nest));
                Assert.That(NestComp.SpawnedMinions, Does.Contain(body));
            }

            Assert.That(NestComp.UnclaimedSpawners, Is.Empty);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(Shown, Is.EqualTo(ReplicatorFabricatorState.Idle)));
    }

    [Test]
    public async Task AbortedShellLeavesTheFabricatorIdle()
    {
        await SetupMachine("ReplicatorFabricator");
        await Server.WaitPost(() =>
        {
            SComp<LatheComponent>(_machine).TimeMultiplier = 1;
            Order("ReplicatorShell");
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Shown, Is.EqualTo(ReplicatorFabricatorState.Working));
            var abort = new LatheAbortFabricationMessage { Actor = _replicator };
            SEntMan.System<LatheSystem>().OnLatheAbortFabricationMessage(_machine, SComp<LatheComponent>(_machine), ref abort);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(Shown, Is.EqualTo(ReplicatorFabricatorState.Idle)));
    }

    [Test]
    public async Task DuplicatorGrowsTwoSheetsOutOfOne([Values] bool grown)
    {
        await SetupMachine("ReplicatorDuplicator");
        await Server.WaitAssertion(() =>
        {
            var duplicator = SComp<ReplicatorDuplicatorComponent>(_machine);
            NestComp.CurrentLevel = grown ? duplicator.BoostNestLevel : 1;
            Order(Duplicate);
            var time = SProtoMan.Index(Duplicate).CompleteTime * SComp<LatheComponent>(_machine).TimeMultiplier;
            Assert.That(SComp<LatheProducingComponent>(_machine).ProductionLength.TotalSeconds,
                Is.EqualTo(time.TotalSeconds * (grown ? duplicator.BoostTimeMultiplier : 1)).Within(0.001));
        });
        await RunSeconds(1);
        await Server.WaitAssertion(() => Assert.That(LooseSheets(), Is.EqualTo(SComp<ReplicatorDuplicatorComponent>(_machine).Output)));
    }

    [Test]
    public async Task FoundryIsBuiltOnceInARoomOfItsOwn()
    {
        await Setup();
        var delay = (float) SProtoMan.Index(Foundry).Delay.TotalSeconds + 1;
        EntityUid sheets = default;
        EntityUid wall = default;

        void Build(Vector2i tile)
        {
            SEntMan.EventBus.RaiseLocalEvent(sheets, new ReplicatorBuildSelectMessage(Foundry) { Actor = _replicator });
            SEntMan.EventBus.RaiseLocalEvent(sheets, new AfterInteractEvent(_replicator, sheets, null, At(tile), true));
        }

        await Server.WaitPost(() =>
        {
            _replicator = Replicator(Site);
            sheets = GiveSheets(_replicator, 30);
            NestComp.CurrentLevel = 3;
            LayHiveFloor(Side, 0);
            Build(Side);
        });
        await RunSeconds(delay);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorColossusFoundry"), Is.Null, "One tile of hive floor is not enough");
            LayHiveFloor(Side, 1);
            wall = Spawn("WallSolid", Side + new Vector2i(1, 1));
            Build(Side);
        });
        await RunSeconds(delay);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorColossusFoundry"), Is.Null, "A wall is in the way");
            SDeleteNow(wall);
            Build(Side);
        });
        await RunSeconds(delay);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorColossusFoundry"), Is.Not.Null);
            LayHiveFloor(Site + new Vector2i(0, 4), 1);
            Build(Site + new Vector2i(0, 4));
        });
        await RunSeconds(delay);
        await Server.WaitAssertion(() => Assert.That(SEntMan.Count<ReplicatorColossusFoundryComponent>(), Is.EqualTo(1)));
    }

    [Test]
    public async Task FoundryTakesItsPartsInOrder()
    {
        await SetupMachine("ReplicatorColossusFoundry");
        var foundry = SComp<ReplicatorColossusFoundryComponent>(_machine);
        foundry.InsertTime = TimeSpan.FromSeconds(0.1);

        async Task Insert(EntProtoId proto)
        {
            await Server.WaitPost(() =>
            {
                var part = Spawn(proto, Site);
                var hand = SComp<ReplicatorSheetHandComponent>(_replicator).HandId;
                Assert.That(Hands.TryPickup(_replicator, part, hand, checkActionBlocker: false), Is.True);
                SEntMan.EventBus.RaiseLocalEvent(_machine, new InteractUsingEvent(_replicator, part, _machine, At(Side)));
            });
            await RunTicksSync(15);
            await Server.WaitPost(() =>
            {
                if (Hands.TryGetHeldItem(_replicator, SComp<ReplicatorSheetHandComponent>(_replicator).HandId, out var left))
                    SDeleteNow(left.Value);
            });
        }

        AlternativeVerb Initialize()
        {
            var name = Server.ResolveDependency<Robust.Shared.Localization.ILocalizationManager>().GetString("replicator-colossus-foundry-verb-initialize");
            return SEntMan.System<SharedVerbSystem>()
                .GetLocalVerbs(_machine, _replicator, typeof(AlternativeVerb), true)
                .OfType<AlternativeVerb>()
                .Single(verb => verb.Text == name);
        }

        await Insert(foundry.Parts[^1]);
        Assert.That(foundry.Stage, Is.Zero, "The core goes in last");
        for (var i = 0; i < foundry.Parts.Count; i++)
        {
            await Server.WaitAssertion(() => Assert.That(Initialize().Disabled, Is.True));
            await Insert(foundry.Parts[i]);
            Assert.That(foundry.Stage, Is.EqualTo(i + 1), foundry.Parts[i].Id);
        }

        EntityUid colossus = default;
        await Server.WaitAssertion(() =>
        {
            var verb = Initialize();
            Assert.That(verb.Disabled, Is.False);
            verb.Act!();
            Assert.That(Initialize().Disabled, Is.True, "It is already waiting for a mind");

            colossus = Spawn("MobReplicatorColossus", Side);
            Claim(foundry.WaitingSpawner!.Value, colossus);
            Assert.That(SComp<ReplicatorComponent>(colossus).MyNest, Is.EqualTo(Nest));
            Assert.That(SEntMan.HasComponent<ReplicatorColossusLaunchComponent>(colossus), Is.True);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.Deleted(_machine), Is.True));
    }

    [Test]
    public async Task FoundryDropsPartsAtItsEdge()
    {
        await SetupMachine("ReplicatorColossusFoundry");
        await Server.WaitPost(() => Order("ReplicatorColossusPartLeg"));
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            var part = SEntMan.EntityQuery<MetaDataComponent>().Single(meta => meta.EntityPrototype?.ID == "ReplicatorColossusPartLeg").Owner;
            Assert.That(DistanceTo(part, Side), Is.InRange(1.5f, 3f));
        });
    }
}
