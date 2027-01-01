#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Shared._Polonium.Replicator;
using Content.Shared.Interaction;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

public sealed class ReplicatorConstructionTest : ReplicatorTestBase
{
    private const string ConvertFloor = "ActionReplicatorConvertFloor";
    private const string ConvertWall = "ActionReplicatorConvertWall";
    private const string Rookie = "MobReplicatorTest";
    private const string Builder = "MobReplicatorTestBuilder3";

    private static readonly Vector2i Site = new(10, 10);
    private static readonly Vector2i Side = Site + new Vector2i(1, 0);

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
}
