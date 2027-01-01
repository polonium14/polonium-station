using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests._Polonium.Medical;
using Content.Server.Abilities.Felinid;
using Content.Shared._Polonium.Nutrition;
using Content.Shared.Actions.Events;
using Content.Shared.Alert;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Rejuvenate;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Nutrition;

/// <summary>
/// Eating past being full slows down, and going too far causes vomiting and a refusal to eat.
/// </summary>
[TestFixture]
[TestOf(typeof(OvereatingSystem))]
public sealed class OvereatingTest : GameTest
{
    private static readonly EntProtoId Food = "FoodBurgerCheese";
    private static readonly EntProtoId Water = "DrinkWaterBottleFull";
    private static readonly ProtoId<ReagentPrototype> Nutriment = "Nutriment";
    private static readonly ProtoId<ReagentPrototype> Protein = "Protein";
    private static readonly ProtoId<ReagentPrototype> Vitamin = "Vitamin";
    private const string QuickRefusalHuman = "OvereatingTestQuickRefusalHuman";

    [TestPrototypes]
    private const string Prototypes = $@"
- type: entity
  parent: MobHuman
  id: {QuickRefusalHuman}
  components:
  - type: Overeating
    refusalDuration: 2
";

    private async Task<Entity<SatiationComponent>> Spawn(EntProtoId species)
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;
        await Server.WaitPost(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            body = SEntMan.SpawnAtPosition(species, map.GridCoords);
        });
        return (body, SEntMan.GetComponent<SatiationComponent>(body));
    }

    private void SetHunger(Entity<SatiationComponent> body, float value)
    {
        SEntMan.System<SatiationSystem>().SetValue(body, SatiationSystem.Hunger, value);
    }

    private float Hunger(Entity<SatiationComponent> body)
    {
        return SEntMan.System<SatiationSystem>().GetValueOrNull(body, SatiationSystem.Hunger)!.Value;
    }

    private bool CanConsume(EntityUid body, EntProtoId item)
    {
        var uid = SEntMan.SpawnAtPosition(item, SEntMan.GetComponent<TransformComponent>(body).Coordinates);
        var solution = SEntMan.GetComponent<EdibleComponent>(uid).Solution;
        Assert.That(SEntMan.System<SharedSolutionContainerSystem>().TryGetSolution(uid, solution, out _, out var contents));

        var ev = new ConsumeAttemptEvent(body, contents!);
        SEntMan.EventBus.RaiseLocalEvent(body, ref ev);
        return !ev.Cancelled;
    }

    private EntityUid Stomach(EntityUid body)
    {
        return SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities
            .Single(o => SEntMan.HasComponent<StomachComponent>(o));
    }

    private float StomachVolume(EntityUid stomach)
    {
        Assert.That(SEntMan.System<SharedSolutionContainerSystem>()
            .TryGetSolution(stomach, StomachSystem.DefaultSolutionName, out _, out var solution));
        return solution!.Volume.Float();
    }

    [TestCase(200, 1f, null)]
    [TestCase(290, 0.9f, "Overeaten")]
    [TestCase(390, 0.75f, "Overstuffed")]
    public async Task StagesSlowDownAndShowAlert(int hunger, float speed, string alert)
    {
        var body = await Spawn("MobHuman");
        await Server.WaitAssertion(() =>
        {
            SetHunger(body, hunger);

            var modifier = SEntMan.GetComponent<SatiationSpeedModifierComponent>(body);
            var alerts = SEntMan.System<AlertsSystem>();
            Assert.Multiple(() =>
            {
                Assert.That(modifier.Satiations[SatiationSystem.Hunger].Current, Is.EqualTo(speed));
                // Alerts of one category share a key, so IsShowingAlert can't tell them apart.
                var shown = alerts.TryGetAlertState(body.Owner, AlertKey.ForCategory("Hunger"), out var state);
                Assert.That(shown ? state.Type.Id : null, Is.EqualTo(alert));
            });
        });
    }

    [Test]
    public async Task ReachingTheMaximumEmptiesTheStomachAndRefusesFood()
    {
        var body = await Spawn("MobHuman");
        var stomach = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            Assert.That(CanConsume(body, Food), "Eating is allowed before overeating.");

            stomach = Stomach(body);
            Assert.That(SEntMan.System<StomachSystem>().TryTransferSolution(stomach, new Solution(Nutriment, 50)));
            SetHunger(body, 400);
        });
        await Pair.RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Hunger(body), Is.EqualTo(300).Within(0.1));
                Assert.That(StomachVolume(stomach), Is.Zero);
                Assert.That(CanConsume(body, Food), Is.False, "Nutritious food is refused.");
                Assert.That(CanConsume(body, Water), "Water is still allowed.");
            });

            var ingestion = SEntMan.System<IngestionSystem>();
            var burger = SEntMan.SpawnAtPosition(Food, SEntMan.GetComponent<TransformComponent>(body).Coordinates);
            Assert.That(ingestion.CanConsume(body, burger), Is.False, "The ingestion system respects the refusal.");
        });
    }

    [Test]
    public async Task RefusalEnds()
    {
        var body = await Spawn(QuickRefusalHuman);
        await Server.WaitAssertion(() =>
        {
            SetHunger(body, 400);
        });
        await Pair.RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(CanConsume(body, Food), Is.False));
        await Pair.RunSeconds(3);
        await Server.WaitAssertion(() => Assert.That(CanConsume(body, Food)));
    }

    [Test]
    public async Task DigestingTooMuchCausesVomiting()
    {
        var body = await Spawn("MobHuman");
        await Server.WaitAssertion(() =>
        {
            SetHunger(body, 350);
            Assert.That(SEntMan.System<StomachSystem>().TryTransferSolution(Stomach(body), new Solution(Nutriment, 50)));
        });
        await Pair.RunSeconds(25);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Hunger(body), Is.LessThanOrEqualTo(305));
                Assert.That(CanConsume(body, Food), Is.False);
            });
        });
    }

    [Test]
    public async Task RejuvenatingDoesNotCauseVomiting()
    {
        var body = await Spawn("MobHuman");
        await Server.WaitAssertion(() =>
        {
            SetHunger(body, 400);
            SEntMan.EventBus.RaiseLocalEvent(body, new RejuvenateEvent());
        });
        await Pair.RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Hunger(body), Is.EqualTo(200).Within(0.1));
                Assert.That(CanConsume(body, Food));
            });
        });
    }

    /// <summary>
    /// Reagents digested together with the one that caused the vomiting must not feed the mob afterwards.
    /// </summary>
    [Test]
    public async Task VomitedFoodDoesNotFeed()
    {
        var body = await Spawn("MobHuman");
        await Server.WaitAssertion(() =>
        {
            SetHunger(body, 399);
            var food = new Solution(Nutriment, 20);
            food.AddReagent(Protein, 20);
            food.AddReagent(Vitamin, 20);
            Assert.That(SEntMan.System<StomachSystem>().TryTransferSolution(Stomach(body), food));
        });
        await Pair.RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(CanConsume(body, Food), Is.False, "The mob should have vomited.");
                Assert.That(Hunger(body), Is.LessThanOrEqualTo(300));
                Assert.That(StomachVolume(Stomach(body)), Is.Zero);
            });
        });
    }

    [Test]
    public async Task FelinidRefusesMouseAfterVomiting()
    {
        var body = await Spawn("MobFelinid");
        var mouse = EntityUid.Invalid;
        await Server.WaitPost(() => SetHunger(body, 400));
        await Pair.RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            // Hunger alone no longer stops the felinid.
            SetHunger(body, 150);
            mouse = SEntMan.SpawnAtPosition("MobMouse", SEntMan.GetComponent<TransformComponent>(body).Coordinates);
            SEntMan.GetComponent<FelinidComponent>(body).EatActionTarget = mouse;

            SEntMan.EventBus.RaiseLocalEvent(body, new EatMouseActionEvent());
            Assert.That(SEntMan.EntityExists(mouse), "The mouse should be refused.");

            SEntMan.EventBus.RaiseLocalEvent(body, new RejuvenateEvent());
            SetHunger(body, 150);
            SEntMan.EventBus.RaiseLocalEvent(body, new EatMouseActionEvent());
            Assert.That(SEntMan.EntityExists(mouse), Is.False, "The mouse should be eaten without the refusal.");
        });
    }

    /// <summary>
    /// Animals can't overeat, so nothing keeps them from the maximum.
    /// </summary>
    [Test]
    public async Task RejuvenatingFillsAnimals()
    {
        var mouse = await Spawn("MobMouse");
        await Server.WaitAssertion(() =>
        {
            SetHunger(mouse, 10);
            SEntMan.EventBus.RaiseLocalEvent(mouse, new RejuvenateEvent());
            Assert.That(Hunger(mouse), Is.EqualTo(35).Within(0.1));
        });
    }

    [TestCase("MobHuman")]
    [TestCase("MobDiona")]
    [TestCase("MobRodentia")]
    public async Task ExcessWearsOffAtTheSameRate(string species)
    {
        var body = await Spawn(species);
        await Server.WaitPost(() => SetHunger(body, 290));
        await Pair.RunSeconds(30);
        await Server.WaitAssertion(() => Assert.That(Hunger(body), Is.EqualTo(285).Within(0.5)));
    }
}
