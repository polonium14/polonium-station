#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.Shared._Polonium.Replicator;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

public sealed class ReplicatorConstructionTest : ReplicatorTestBase
{
    private const string ConvertFloor = "ActionReplicatorConvertFloor";
    private const string ConvertWall = "ActionReplicatorConvertWall";
    private const string ReinforceWall = "ActionReplicatorReinforceWall";
    private const string BuildWall = "ActionReplicatorBuildWall";
    private const string Holowall = "ActionReplicatorHolowall";
    private const string Rookie = "MobReplicatorTest";
    private const string Builder = "MobReplicatorTestBuilder3";

    private static readonly Vector2i Site = new(10, 10);
    private static readonly Vector2i Side = Site + new Vector2i(1, 0);
    private static readonly ProtoId<ReplicatorStructurePrototype> Duplicator = "Duplicator";

    private EntityUid _replicator;

    private async Task SetupBuilder(string proto = Rookie, int stock = 5000)
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            _replicator = Replicator(Site, proto);
            Stock = stock;
        });
        await RunTicksSync(5);
    }

    private Dictionary<ProtoId<ReplicatorStructurePrototype>, ReplicatorBuildMenuEntry> OpenMenu(EntityUid sheets)
    {
        SEntMan.EventBus.RaiseLocalEvent(sheets, new UseInHandEvent(_replicator));
        var state = (ReplicatorBuildMenuState) SComp<UserInterfaceComponent>(sheets).States[ReplicatorBuildUiKey.Key];
        return state.Entries.ToDictionary(entry => entry.Structure);
    }

    private void Place(EntityUid sheets, ProtoId<ReplicatorStructurePrototype> structure, Vector2i tile)
    {
        SEntMan.EventBus.RaiseLocalEvent(sheets, new ReplicatorBuildSelectMessage(structure) { Actor = _replicator });
        SEntMan.EventBus.RaiseLocalEvent(sheets, new AfterInteractEvent(_replicator, sheets, null, At(tile), true));
    }

    private float Seconds(ProtoId<ReplicatorStructurePrototype> structure)
    {
        return (float) SProtoMan.Index(structure).Delay.TotalSeconds + 1;
    }

    [TestCase(Rookie, 1)]
    [TestCase(Builder, 5)]
    public async Task TakesOverTheFloor(string proto, int tiles)
    {
        await SetupBuilder(proto);
        var stock = Stock;
        await Server.WaitAssertion(() => Assert.That(Use(_replicator, ConvertFloor), Is.True));
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            var around = new[] { Site, Side, Site + new Vector2i(-1, 0), Site + new Vector2i(0, 1), Site + new Vector2i(0, -1) };
            Assert.That(IsHiveFloor(Site), Is.True);
            Assert.That(around.Count(IsHiveFloor), Is.EqualTo(tiles));
            Assert.That(Stock, Is.EqualTo(stock - tiles * ActionEvent<ReplicatorConvertFloorActionEvent>(_replicator, ConvertFloor).Cost));
            Assert.That(Use(_replicator, ConvertFloor), Is.False, "It is theirs already");
        });
    }

    [TestCase("WallSolid", "WallReplicator")]
    [TestCase("WallReinforced", "WallReplicatorReinforced")]
    [TestCase("WallSolidDiagonal", null)]
    [TestCase("WallReplicator", null)]
    public async Task TakesOverWalls(string before, string? after)
    {
        await SetupBuilder();
        var stock = Stock;
        await Server.WaitAssertion(() =>
        {
            Assert.That(UseAt(_replicator, ConvertWall, Side), Is.False, "There is no wall");
            Spawn(before, Side);
            Assert.That(UseAt(_replicator, ConvertWall, Side), Is.EqualTo(after != null));
        });
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, after ?? before), Is.Not.Null);
            if (after == null)
                return;

            Assert.That(Standing(Side, before), Is.Null);
            Assert.That(Stock, Is.EqualTo(stock - ActionEvent<ReplicatorConvertWallActionEvent>(_replicator, ConvertWall).Cost));
        });
    }

    [Test]
    public async Task ReinforcesOnlyItsPlainWalls()
    {
        await SetupBuilder(Builder);
        var stock = Stock;
        await Server.WaitAssertion(() =>
        {
            var wall = Spawn("WallSolid", Side);
            Assert.That(UseAt(_replicator, ReinforceWall, Side), Is.False);
            SDeleteNow(wall);
            Spawn("WallReplicator", Side);
            Assert.That(UseAt(_replicator, ReinforceWall, Side), Is.True);
        });
        await RunSeconds((float) ActionEvent<ReplicatorReinforceWallActionEvent>(_replicator, ReinforceWall).Delay.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "WallReplicator"), Is.Null);
            Assert.That(Standing(Side, "WallReplicatorReinforced"), Is.Not.Null);
            Assert.That(Stock, Is.EqualTo(stock - ActionEvent<ReplicatorReinforceWallActionEvent>(_replicator, ReinforceWall).Cost));
            Assert.That(UseAt(_replicator, ReinforceWall, Side), Is.False);
        });
    }

    [Test]
    public async Task RaisesWallsOnFreeHiveFloor()
    {
        await SetupBuilder();
        await Server.WaitAssertion(() =>
        {
            var stock = Stock;
            Assert.That(UseAt(_replicator, BuildWall, Side), Is.False, "It is still station floor");
            LayHiveFloor(Side, 0);
            Stock = 0;
            Assert.That(UseAt(_replicator, BuildWall, Side), Is.False, "There is nothing to pay with");
            Stock = stock;
            var mouse = Spawn("MobMouse", Side);
            Assert.That(UseAt(_replicator, BuildWall, Side), Is.False, "Somebody stands there");
            SDeleteNow(mouse);
        });
        await RunTicksSync(2);

        var before = Stock;
        await Server.WaitAssertion(() => Assert.That(UseAt(_replicator, BuildWall, Side), Is.True));
        await RunSeconds((float) ActionEvent<ReplicatorBuildActionEvent>(_replicator, BuildWall).Delay.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "WallReplicator"), Is.Not.Null);
            Assert.That(Stock, Is.EqualTo(before - ActionEvent<ReplicatorBuildActionEvent>(_replicator, BuildWall).Cost));
        });
    }

    [Test]
    public async Task ProjectsOneHolowallPerTile()
    {
        await SetupBuilder();
        await Server.WaitAssertion(() =>
        {
            var stock = Stock;
            Assert.That(Use(_replicator, Holowall), Is.True);
            Assert.That(Standing(Site, "ReplicatorHolowall"), Is.Not.Null);
            Assert.That(Use(_replicator, Holowall), Is.False);
            Assert.That(Stock, Is.EqualTo(stock - ActionEvent<ReplicatorHolowallActionEvent>(_replicator, Holowall).Cost));
        });
    }

    [Test]
    public async Task BuildsWithSheetsAndTheNestCoversTheRest()
    {
        await SetupBuilder(stock: 100);
        EntityUid sheets = default;
        await Server.WaitAssertion(() =>
        {
            LayHiveFloor(Site, 1);
            sheets = GiveSheets(_replicator, 2);
            Place(sheets, "Fabricator", Side);
        });
        await RunSeconds(Seconds("Fabricator"));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorFabricator"), Is.Null, "It costs four sheets, there were three");
            Stock = 250;
            Place(sheets, "Fabricator", Side);
        });
        await RunSeconds(Seconds("Fabricator"));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorFabricator"), Is.Not.Null);
            Assert.That(Stock, Is.EqualTo(50));
            Assert.That(SEntMan.Deleted(sheets), Is.True);
        });
    }

    [Test]
    public async Task MenuKnowsLevelsAndPrices()
    {
        await SetupBuilder();
        EntityUid sheets = default;
        await Server.WaitAssertion(() =>
        {
            LayHiveFloor(Site, 1);
            sheets = GiveSheets(_replicator, 30);
            var menu = OpenMenu(sheets);
            foreach (var structure in SProtoMan.EnumeratePrototypes<ReplicatorStructurePrototype>())
            {
                Assert.That(menu[structure.ID].Cost, Is.EqualTo(structure.Cost));
                Assert.That(menu[structure.ID].Unlocked, Is.EqualTo(structure.MinNestLevel <= NestComp.CurrentLevel));
            }

            Place(sheets, Duplicator, Side);
        });
        await RunSeconds(Seconds(Duplicator));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorDuplicator"), Is.Null, "The nest is too small for it");
            NestComp.CurrentLevel = 2;
            Place(sheets, Duplicator, Side);
        });
        await RunSeconds(Seconds(Duplicator));
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(Side, "ReplicatorDuplicator"), Is.Not.Null);
            Assert.That(SComp<StackComponent>(sheets).Count, Is.EqualTo(30 - SProtoMan.Index(Duplicator).Cost));

            var duplicator = SProtoMan.Index(Duplicator);
            Assert.That(OpenMenu(sheets)[Duplicator].Cost, Is.EqualTo((int) (duplicator.Cost * duplicator.CostGrowth)));
        });
    }
}
