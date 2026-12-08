using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Body;
using Content.Shared.Mind;
using NUnit.Framework;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Polonium.Body;

/// <summary>
/// A player whose oxygen saturation drops hears the station fade; the client gets the level to muffle with.
/// The pair is discarded afterwards: the session stays attached to an entity this test made.
/// </summary>
[TestFixture]
[TestOf(typeof(LowOxygenSymptomsSystem))]
public sealed class HypoxiaMuffleTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task SuffocatingPlayerGetsMuffled()
    {
        // No air on the test map: the player's saturation falls.
        var map = await Pair.CreateTestMap();
        EntityUid player = default;
        EntityUid bystander = default;

        await Server.WaitPost(() =>
        {
            player = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            bystander = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var minds = SEntMan.System<SharedMindSystem>();
            var mind = minds.CreateMind(ServerSession!.UserId);
            minds.TransferTo(mind, player);
        });

        await Pair.RunSeconds(25);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<HypoxiaMuffleComponent>(player, out var muffle) && muffle.Level > 0f,
                "A suffocating player's sound is muffled.");
            Assert.That(SEntMan.HasComponent<HypoxiaMuffleComponent>(bystander), Is.False, "A body nobody plays hears nothing anyway.");
        });

        await Client.WaitAssertion(() =>
        {
            var local = CEntMan.GetEntity(SEntMan.GetNetEntity(player));
            Assert.That(CEntMan.TryGetComponent<HypoxiaMuffleComponent>(local, out var muffle) && muffle.Level > 0f,
                "The client gets the level to muffle the volume with.");
        });
    }
}
