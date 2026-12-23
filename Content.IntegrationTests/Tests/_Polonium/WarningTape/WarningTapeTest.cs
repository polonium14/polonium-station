using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Polonium.WarningTape.Components;
using Content.Shared.CCVar;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Systems;

namespace Content.IntegrationTests.Tests._Polonium.WarningTape;

public sealed class WarningTapeTest : InteractionTest
{
    private const string Roll = "WarningTapeRollEngineering";
    private const string Tape = "WarningTapeEngineering";
    private const string Cutter = "Wirecutter";
    private const string SensorFixture = "tape_sensor";

    private TapeRollComponent RollComp(NetEntity roll) => SEntMan.GetComponent<TapeRollComponent>(ToServer(roll));

    private NetCoordinates GridPoint(float x, float y)
    {
        return SEntMan.GetNetCoordinates(MapData.GridCoords.Offset(new Vector2(x, y)));
    }

    private async Task Click(float x, float y)
    {
        await Interact(null, GridPoint(x, y), awaitDoAfters: false);
    }

    private async Task MovePlayer(float x, float y)
    {
        await Server.WaitPost(() => Transform.SetCoordinates(SPlayer, ToServer(GridPoint(x, y))));
        await RunTicks(1);
    }

    private async Task SetFloor(int fromX, int toX)
    {
        for (var x = fromX; x <= toX; x++)
        {
            await SetTile(Plating, GridPoint(x + 0.5f, 0.5f), MapData.Grid);
        }
    }

    private List<EntityUid> PlacedTapes()
    {
        var tapes = new List<EntityUid>();
        var query = SEntMan.EntityQueryEnumerator<TapeVisualsComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            tapes.Add(uid);
        }

        return tapes;
    }

    /// <summary>
    /// The first click anchors the tape, the second one spawns a line whose end, tile count and sensor fixture all
    /// match the distance between the clicks.
    /// </summary>
    [Test]
    public async Task TwoClicksPlaceTape()
    {
        await SetFloor(0, 4);
        var roll = await PlaceInHands(Roll);

        await Click(1f, 0.5f);
        Assert.That(RollComp(roll).PendingStart, Is.Not.Null, "the first click should anchor the tape");
        Assert.That(PlacedTapes(), Is.Empty);

        await MovePlayer(3.5f, 0.5f);
        await Click(4f, 0.5f);

        Assert.That(RollComp(roll).PendingStart, Is.Null, "the second click should clear the anchor");
        var tapes = PlacedTapes();
        Assert.That(tapes, Has.Count.EqualTo(1));

        var tape = tapes[0];
        var visuals = SEntMan.GetComponent<TapeVisualsComponent>(tape);
        var tileLength = RollComp(roll).TileLength;
        const int expectedTiles = 3;

        await Server.WaitAssertion(() =>
        {
            var start = Transform.GetMapCoordinates(tape).Position;
            var end = Transform.ToMapCoordinates(visuals.End).Position;
            var fixture = SEntMan.System<FixtureSystem>().GetFixtureOrNull(tape, SensorFixture);
            Assert.That(fixture, Is.Not.Null);
            // compare vertices, the AABB also includes the polygon skin radius
            var polygon = (PolygonShape) fixture!.Shape;
            var xs = polygon.Vertices.Take(polygon.VertexCount).Select(v => v.X).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(visuals.TileCount, Is.EqualTo(expectedTiles));
                Assert.That(start.X, Is.EqualTo(MapData.GridCoords.Position.X + 1f).Within(0.01f));
                Assert.That((end - start).Length(), Is.EqualTo(expectedTiles * tileLength).Within(0.01f));
                Assert.That(xs.Max() - xs.Min(), Is.EqualTo(expectedTiles * tileLength).Within(0.01f));
                Assert.That(fixture.Hard, Is.False);
            });
        });
    }

    /// <summary>
    /// A line longer than the CVar limit is refused and the anchor is cleared.
    /// </summary>
    [Test]
    public async Task TooLongLineIsRejected()
    {
        await Server.WaitPost(() => Server.CfgMan.SetCVar(CCVars.WarningTapeMaxTiles, 2));
        try
        {
            await SetFloor(0, 3);
            var roll = await PlaceInHands(Roll);

            await Click(1f, 0.5f);
            // still within the 2 tile snap distance of the anchor
            await MovePlayer(2.5f, 0.5f);
            Assert.That(RollComp(roll).PendingStart, Is.Not.Null);

            // 2.2 tiles from the anchor
            await Click(3.2f, 0.5f);

            Assert.That(PlacedTapes(), Is.Empty);
            Assert.That(RollComp(roll).PendingStart, Is.Null);
        }
        finally
        {
            await Server.WaitPost(() => Server.CfgMan.SetCVar(CCVars.WarningTapeMaxTiles, CCVars.WarningTapeMaxTiles.DefaultValue));
        }
    }

    /// <summary>
    /// Walking away from the anchor further than the limit snaps the tape.
    /// </summary>
    [Test]
    public async Task WalkingTooFarSnapsTape()
    {
        var roll = await PlaceInHands(Roll);
        await Click(1f, 0.5f);
        Assert.That(RollComp(roll).PendingStart, Is.Not.Null);

        var maxTiles = Server.CfgMan.GetCVar(CCVars.WarningTapeMaxTiles);
        await MovePlayer(1f + maxTiles * RollComp(roll).TileLength + 1f, 0.5f);
        await RunTicks(2);

        Assert.That(RollComp(roll).PendingStart, Is.Null);
        Assert.That(RollComp(roll).PendingUser, Is.Null);
    }

    /// <summary>
    /// Dropping the roll cancels the pending placement.
    /// </summary>
    [Test]
    public async Task DroppingRollCancelsPlacement()
    {
        var roll = await PlaceInHands(Roll);
        await Click(1f, 0.5f);
        Assert.That(RollComp(roll).PendingStart, Is.Not.Null);

        await Drop();

        Assert.That(RollComp(roll).PendingStart, Is.Null);
        Assert.That(RollComp(roll).PendingUser, Is.Null);
    }

    /// <summary>
    /// Tearing the tape down with an empty hand removes it after the do-after.
    /// </summary>
    [Test]
    public async Task TearDownWithHand()
    {
        await SpawnTarget(Tape);
        await Interact();
        AssertDeleted();
    }

    /// <summary>
    /// A cancelled do-after leaves the tape in place.
    /// </summary>
    [Test]
    public async Task CancelledTearDownKeepsTape()
    {
        await SpawnTarget(Tape);
        await Interact(awaitDoAfters: false);
        await CancelDoAfters();
        await RunTicks(5);
        AssertExists();
    }

    /// <summary>
    /// A cutting tool removes the tape at once, without a do-after.
    /// </summary>
    [Test]
    public async Task CuttingToolRemovesInstantly()
    {
        await SpawnTarget(Tape);
        await InteractUsing(Cutter, awaitDoAfters: false);
        Assert.That(ActiveDoAfters, Is.Empty);
        AssertDeleted();
    }

    /// <summary>
    /// Tearing down two different tapes runs two do-afters, while clicking the same tape again cancels the first one.
    /// </summary>
    [Test]
    public async Task DuplicateDetectionPerTape()
    {
        await SetTile(Plating, GridPoint(0.5f, 1.5f), MapData.Grid);
        var first = await SpawnTarget(Tape);
        var second = await Spawn(Tape, GridPoint(0.5f, 1.5f));

        await Interact(first, TargetCoords, awaitDoAfters: false);
        await Interact(first, TargetCoords, awaitDoAfters: false);
        Assert.That(ActiveDoAfters, Is.Empty, "clicking the same tape again should cancel tearing it down");

        await Interact(first, TargetCoords, awaitDoAfters: false);
        await Interact(second, GridPoint(0.5f, 1.5f), awaitDoAfters: false);
        Assert.That(ActiveDoAfters.Count(), Is.EqualTo(2), "different tapes should not count as duplicates");

        await AwaitDoAfters(maxExpected: 2);
        AssertDeleted(first);
        AssertDeleted(second);
    }
}
