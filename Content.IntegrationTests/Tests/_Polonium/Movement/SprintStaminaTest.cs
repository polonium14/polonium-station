using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests._Polonium.Medical;
using Content.Server.Gravity;
using Content.Shared.Damage.Components;
using Content.Shared.Gravity;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Sprinting;
using Content.Shared.Stunnable;
using NUnit.Framework;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Polonium.Movement;

[TestFixture]
[TestOf(typeof(SharedSprintingSystem))]
public sealed class SprintStaminaTest : GameTest
{
    /// <summary>
    /// Sprinting spends stamina up to the first slowdown (60), stops there without a knockdown and leaves the runner
    /// slowed until it may sprint again, refuses a new sprint until then, and the stamina then recovers on its own.
    /// </summary>
    [Test]
    public async Task SprintSpendsStaminaUpToTheFirstSlowdown()
    {
        var map = await Pair.CreateTestMap();
        var runner = EntityUid.Invalid;

        await Server.WaitPost(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var gravity = SEntMan.EnsureComponent<GravityComponent>(map.Grid);
            SEntMan.System<GravitySystem>().EnableGravity(map.Grid, gravity);
            // After enabling: an inherent gravity ignores EnableGravity, but no generator turns it off again.
            gravity.Inherent = true;
        });
        await Pair.RunTicksSync(5);

        await Server.WaitPost(() =>
        {
            runner = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.System<SharedGravitySystem>().IsWeightless(runner), Is.False, "Sanity check: the runner has gravity."));

        await Server.WaitPost(() => SEntMan.EventBus.RaiseLocalEvent(runner, new SprintToggleEvent(true)));
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            var stamina = SEntMan.GetComponent<StaminaComponent>(runner);
            Assert.That(SEntMan.GetComponent<SprinterComponent>(runner).IsSprinting, "Three seconds is well within a full sprint.");
            Assert.That(stamina.StaminaDamage, Is.InRange(25f, 40f), "About 11 stamina per second of sprinting.");
        });

        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            var stamina = SEntMan.GetComponent<StaminaComponent>(runner);
            var move = SEntMan.GetComponent<MovementSpeedModifierComponent>(runner);
            Assert.That(SEntMan.GetComponent<SprinterComponent>(runner).IsSprinting, Is.False, "The sprint should end at the first slowdown.");
            Assert.That(stamina.StaminaDamage, Is.EqualTo(60f).Within(0.5f), "Sprinting never tires a body past the first slowdown.");
            Assert.That(stamina.Critical, Is.False);
            Assert.That(move.CurrentWalkSpeed, Is.LessThan(move.BaseWalkSpeed), "A spent runner is slowed by the stamina itself.");
        });

        await Server.WaitPost(() => SEntMan.EventBus.RaiseLocalEvent(runner, new SprintToggleEvent(true)));
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<SprinterComponent>(runner).IsSprinting, Is.False, "Too tired for a new sprint."));

        // Once the stamina drops below its own slowdown, the sprint keeps the runner slowed until it may sprint again.
        await Pair.RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            var move = SEntMan.GetComponent<MovementSpeedModifierComponent>(runner);
            Assert.That(SEntMan.GetComponent<StaminaComponent>(runner).StaminaDamage, Is.LessThan(60f));
            Assert.That(SEntMan.HasComponent<SlowedDownComponent>(runner), "Still slowed while too tired to sprint.");
            Assert.That(move.CurrentWalkSpeed, Is.EqualTo(move.BaseWalkSpeed * 0.7f).Within(0.01f), "One slowdown, never both stacked.");
        });

        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<SlowedDownComponent>(runner), Is.False, "Free to sprint, no longer slowed.");
            Assert.That(SEntMan.GetComponent<SprinterComponent>(runner).StaminaExhausted, Is.False);
        });

        await Pair.RunSeconds(25);

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<StaminaComponent>(runner).StaminaDamage, Is.Zero, "Stamina recovers on its own after a sprint."));
    }
}
