using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests._Polonium.Medical;
using Content.Shared._Polonium.Body;
using Content.Shared.ActionBlocker;
using Content.Shared.StatusEffectNew;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Body;

[TestFixture]
[TestOf(typeof(AwarenessSystem))]
public sealed class AwarenessTest : GameTest
{
    private static readonly EntProtoId Analgesia = "StatusEffectAnalgesia";

    /// <summary>
    /// An awake body notices things and can emote; out cold it notices nothing and its emotes are dropped
    /// quietly at the attempt, and a painkiller makes it painless while it stays aware.
    /// </summary>
    [Test]
    public async Task UnconsciousBodiesNoticeNothingAndPainkillersNumb()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var awareness = SEntMan.System<AwarenessSystem>();
            var status = SEntMan.System<StatusEffectsSystem>();
            var blocker = SEntMan.System<ActionBlockerSystem>();
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);

            Assert.That(awareness.IsOblivious(body), Is.False);
            Assert.That(blocker.CanEmote(body), "Sanity check: an awake body can emote.");

            Assert.That(status.TryAddStatusEffectDuration(body, AwarenessSystem.Unconscious, TimeSpan.FromMinutes(1)));
            Assert.That(awareness.IsUnresponsive(body));
            Assert.That(awareness.IsOblivious(body));
            Assert.That(blocker.CanEmote(body), Is.False, "An unconscious body's emotes stop at the attempt, without a \"can't\" popup.");

            Assert.That(status.TryRemoveStatusEffect(body, AwarenessSystem.Unconscious));
            Assert.That(status.TryAddStatusEffectDuration(body, Analgesia, TimeSpan.FromMinutes(1)));
        });

        // Status effects come and go as entities, so give the removal a few ticks.
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            var awareness = SEntMan.System<AwarenessSystem>();
            Assert.That(awareness.IsPainless(body));
            Assert.That(awareness.IsOblivious(body), Is.False, "Painkillers numb, they don't knock out.");
        });
    }
}
