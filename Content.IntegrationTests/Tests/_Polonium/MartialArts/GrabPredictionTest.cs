#nullable enable
using Content.IntegrationTests.Tests.Interaction;
using Content.Shared._Polonium.Grab;
using Content.Shared.CombatMode;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Input;
using Content.Shared.Movement.Pulling.Systems;

namespace Content.IntegrationTests.Tests._Polonium.MartialArts;

/// <summary>
/// The client must agree with the server about every stage of a grab.
/// </summary>
[TestOf(typeof(GrabSystem))]
public sealed class GrabPredictionTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task ClientKeepsPullingWhileChokingTest()
    {
        await AddGravity();
        await SpawnTarget("MobHuman");
        await Server.WaitPost(() => SEntMan.System<SharedCombatModeSystem>().SetInCombatMode(SPlayer, true));
        await RunTicks(5);

        for (var stage = GrabStage.Soft; stage <= GrabStage.Suffocate; stage++)
        {
            await PressKey(ContentKeyFunctions.TryPullObject, cursorEntity: Target);
            await RunSeconds(1.2f);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(SEntMan.GetComponent<GrabIntentComponent>(SPlayer).Stage, Is.EqualTo(stage));
                Assert.That(CEntMan.GetComponent<GrabIntentComponent>(CPlayer).Stage, Is.EqualTo(stage));
                Assert.That(SEntMan.System<PullingSystem>().GetPulling(SPlayer), Is.EqualTo(STarget));
                Assert.That(CEntMan.System<PullingSystem>().GetPulling(CPlayer), Is.EqualTo(CTarget), $"Client at {stage}");
                Assert.That(CEntMan.System<SharedHandsSystem>().CountFreeHands(CPlayer),
                    Is.EqualTo(SEntMan.System<SharedHandsSystem>().CountFreeHands(SPlayer)));
            }
        }
    }
}
