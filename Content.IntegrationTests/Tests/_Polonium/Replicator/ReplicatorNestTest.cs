#nullable enable
#pragma warning disable RA0002
using System.Linq;
using System.Numerics;
using Content.Server.Destructible;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Chasm;
using Content.Shared.Destructible.Thresholds.Triggers;
using Content.Shared.FixedPoint;
using Content.Shared.Lathe;
using Content.Shared.Mobs;
using Content.Shared.StepTrigger.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

[TestOf(typeof(ReplicatorNestComponent))]
public sealed class ReplicatorNestTest : ReplicatorTestBase
{
    private const float FallTime = 3f;

    private FixedPoint2 NestHealth => SComp<DestructibleComponent>(Nest).Thresholds
        .Select(threshold => threshold.Trigger)
        .OfType<DamageTrigger>()
        .Single()
        .Damage;

    private async Task<EntityUid> Drop(string proto, bool dead = false)
    {
        EntityUid uid = default;
        await Server.WaitPost(() =>
        {
            uid = Spawn(proto, NestTile);
            if (dead)
                MobStates.ChangeMobState(uid, MobState.Dead);
        });
        await RunSeconds(FallTime);
        return uid;
    }

    [Test]
    public async Task QueenOpensANest()
    {
        await Setup(1);
        EntityUid queen = default;
        await Server.WaitAssertion(() =>
        {
            queen = Spawn("MobReplicatorQueen", new Vector2i(10, 10));
            Assert.That(HasAction(queen, "ActionReplicatorSpawnNest"), Is.False, "Nobody plays her yet");
            GiveMind(queen, "queen", Players[0]);
            Use(queen, "ActionReplicatorSpawnNest");
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(HasAction(queen, "ActionReplicatorSpawnNest"), Is.False);
            var nest = SComp<ReplicatorComponent>(queen).MyNest;
            Assert.That(nest, Is.Not.Null.And.Not.EqualTo(Nest));
            Assert.That(SComp<ReplicatorNestComponent>(nest!.Value).SpawnedMinions, Is.EquivalentTo(new[] { queen }));
            Assert.That(DistanceTo(nest.Value, new Vector2i(10, 10)), Is.LessThan(1));
        });
    }

    [TestCase("SheetSteel10", 10, false)]
    [TestCase("Crowbar", 1, false)]
    [TestCase("Bucket", 2, false)]
    [TestCase("ToolboxMechanical", 4, false)]
    [TestCase("CrateGenericSteel", 4, false)]
    [TestCase("MobGoat", 2, true)]
    [TestCase("MobMouse", 0, true)]
    public async Task EatsWhatFallsIn(string proto, int points, bool dead)
    {
        await Setup();
        var uid = await Drop(proto, dead);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(uid), Is.True);
            Assert.That(NestComp.TotalPoints, Is.EqualTo(points));
            Assert.That(Stock, Is.EqualTo(points * SComp<ReplicatorHiveComponent>(Nest).UnitsPerPoint));
        });
    }

    [Test]
    public async Task EatsNobodyWhoIsStillThere()
    {
        await Setup();
        var mouse = await Drop("MobMouse");
        var human = await Drop("MobHuman", true);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(mouse), Is.False);
            Assert.That(SEntMan.Deleted(human), Is.False);
            Assert.That(NestComp.TotalPoints, Is.Zero);
        });
    }

    [Test]
    public async Task ReplisteelAndDeadReplicatorsOnlyFillTheStock()
    {
        await Setup();
        await Drop(Sheet);
        await Server.WaitAssertion(() =>
        {
            Assert.That(NestComp.TotalPoints, Is.Zero);
            Assert.That(Stock, Is.EqualTo(100));
            Stock = 0;
        });

        // They hover, and the nest catches what hovers only at its last level.
        await Server.WaitPost(() => SComp<StepTriggerComponent>(Nest).IgnoreWeightless = true);
        await Drop("MobReplicatorTest", true);
        await Server.WaitAssertion(() =>
        {
            var hive = SComp<ReplicatorHiveComponent>(Nest);
            Assert.That(NestComp.TotalPoints, Is.EqualTo(1));
            Assert.That(Stock, Is.EqualTo((1 + hive.DeadReplicatorPoints) * hive.UnitsPerPoint));
        });
    }

    [Test]
    public async Task GrowsWithEveryMeal()
    {
        await Setup();
        var health = NestHealth;
        var growth = SComp<ReplicatorHiveComponent>(Nest).HealthGrowth;
        await Server.WaitAssertion(() => Assert.That(SComp<StepTriggerComponent>(Nest).IgnoreWeightless, Is.False));

        // 40 for the second level, 80 more for the third, 120 more for every one after it.
        for (var (level, need) = (2, 40); level <= 4; level++)
        {
            await Server.WaitPost(() => NestComp.TotalPoints = need - 1);
            await Drop("Crowbar");
            await Server.WaitAssertion(() =>
            {
                Assert.That(NestComp.CurrentLevel, Is.EqualTo(level));
                Assert.That(SComp<StepTriggerComponent>(Nest).IgnoreWeightless, Is.EqualTo(level >= NestComp.EndgameLevel));
                if (level <= NestComp.EndgameLevel)
                    health *= growth;
                Assert.That(NestHealth.Float(), Is.EqualTo(health.Float()).Within(0.1f));
            });
            need += NestComp.UpgradeAt * Math.Min(level, NestComp.EndgameLevel);
        }
    }

    [Test]
    public async Task MendsItsReplicators()
    {
        await Setup();
        EntityUid near = default;
        EntityUid far = default;
        await Server.WaitPost(() =>
        {
            near = Replicator(NestTile + new Vector2i(1, 1));
            far = Replicator(new Vector2i(15, 15));
            Hurt(near, 40);
            Hurt(far, 40);
        });
        await RunSeconds(5);
        await Server.WaitAssertion(() => Assert.That(Damage.GetTotalDamage(near).Float(), Is.LessThan(Damage.GetTotalDamage(far).Float() - 5)));
    }

    [Test]
    public async Task PrintsSheetsAboveTheReserve()
    {
        await Setup();
        EntityUid replicator = default;
        EntityUid sheet = default;
        await Server.WaitPost(() =>
        {
            replicator = Replicator(NestTile + new Vector2i(1, 1));
            Stock = SComp<ReplicatorHiveComponent>(Nest).WithdrawReserve + 150;
            SEntMan.EventBus.RaiseLocalEvent(Nest, new LatheQueueRecipeMessage("SheetReplisteel", 2) { Actor = replicator });
        });
        await RunSeconds(FallTime);
        await Server.WaitPost(() =>
        {
            Assert.That(LooseSheets(), Is.Zero, "It printed into its reserve");
            SEntMan.EventBus.RaiseLocalEvent(Nest, new LatheQueueRecipeMessage("SheetReplisteel", 1) { Actor = replicator });
        });
        await RunSeconds(FallTime * 2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(LooseSheets(), Is.EqualTo(1), "The fresh sheet fell back in");
            Assert.That(Stock, Is.EqualTo(SComp<ReplicatorHiveComponent>(Nest).WithdrawReserve + 50));

            sheet = SEntMan.AllEntities<ReplicatorBuildMenuComponent>().Single().Owner;
            var hand = SComp<ReplicatorSheetHandComponent>(replicator).HandId;
            Assert.That(Hands.TryPickup(replicator, sheet, hand, checkActionBlocker: false), Is.True);
        });
        await RunTicksSync(5);
        await Server.WaitPost(() =>
        {
            Hands.TryDrop(replicator, SComp<ReplicatorSheetHandComponent>(replicator).HandId, checkActionBlocker: false);
            SEntMan.System<SharedTransformSystem>().SetCoordinates(sheet, At(NestTile));
        });
        await RunSeconds(FallTime);
        await Server.WaitAssertion(() => Assert.That(LooseSheets(), Is.Zero, "A sheet thrown in by hand stays out"));
    }

    [Test]
    public async Task SpillsItsStockWhenDestroyed()
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            Stock = 1000;
            SEntMan.System<DestructibleSystem>().DestroyEntity(Nest);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(Nest), Is.True);
            Assert.That(LooseSheets(), Is.EqualTo(5));
        });
    }

    [Test]
    public async Task LostNestGivesBackTheSizeOfWhatWasFalling()
    {
        await Setup();
        EntityUid crowbar = default;
        await Server.WaitPost(() => crowbar = Spawn("Crowbar", NestTile));
        await RunSeconds(0.6f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ChasmFallingComponent>(crowbar), Is.True);
            SEntMan.System<DestructibleSystem>().DestroyEntity(Nest);
        });
        await RunTicksSync(10);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CComp<Robust.Client.GameObjects.SpriteComponent>(ToClientUid(crowbar)).Scale, Is.EqualTo(Vector2.One));
        });
    }

    [Test]
    public async Task ClientSeesItsLevel()
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            NestComp.CurrentLevel = 2;
            SEntMan.Dirty(Nest, NestComp);
        });
        await RunTicksSync(10);
        await Client.WaitAssertion(() =>
        {
            Assert.That(ShownLayers(), Is.EqualTo(new[] { true, true, false }));
        });
    }

    private bool[] ShownLayers()
    {
        var sprite = CComp<Robust.Client.GameObjects.SpriteComponent>(ToClientUid(Nest));
        var system = CEntMan.System<Robust.Client.GameObjects.SpriteSystem>();
        return new[] { ReplicatorNestVisuals.Level1, ReplicatorNestVisuals.Level2, ReplicatorNestVisuals.Level3 }
            .Select(level => sprite[system.LayerMapGet((ToClientUid(Nest), sprite), level)].Visible)
            .ToArray();
    }
}
