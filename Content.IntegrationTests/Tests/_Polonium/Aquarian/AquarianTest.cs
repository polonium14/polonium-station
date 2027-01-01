#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Aquarian;
using Content.Server.Body.Systems;
using Content.Server.Cloning;
using Content.Server.Emp;
using Content.Server.Polymorph.Systems;
using Content.Shared._Polonium.Aquarian;
using Content.Shared.Body;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Gibbing;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;
using Content.Shared.Rejuvenate;
using Content.Shared.Roles;
using Content.Shared.Station.Systems;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Aquarian;

/// <summary>
/// An aquarian is a fish in a dome on a mechanical chassis. It lives as long as it has water, and it outlives its chassis.
/// </summary>
[TestFixture]
[TestOf(typeof(AquariumDomeSystem))]
public sealed class AquarianTest : GameTest
{
    private const string DomeSolution = AquariumDomeSystem.DomeSolution;

    private static readonly ProtoId<SatiationTypePrototype> Hunger = "Hunger";
    private static readonly ProtoId<StartingGearPrototype> OfficerGear = "VisitorSecurityOfficer";

    private AquariumDomeSystem Domes => SEntMan.System<AquariumDomeSystem>();
    private DamageableSystem Damage => SEntMan.System<DamageableSystem>();
    private MobStateSystem MobState => SEntMan.System<MobStateSystem>();
    private SharedMindSystem Minds => SEntMan.System<SharedMindSystem>();
    private SharedSolutionContainerSystem Solutions => SEntMan.System<SharedSolutionContainerSystem>();
    private SharedInteractionSystem Interaction => SEntMan.System<SharedInteractionSystem>();

    private EntityCoordinates _coords;

    private async Task<EntityUid> SpawnAquarian(string proto = "MobAquarian")
    {
        if (!_coords.IsValid(SEntMan))
            _coords = (await Pair.CreateTestMap()).GridCoords;

        var uid = EntityUid.Invalid;
        await Server.WaitPost(() => uid = SEntMan.SpawnAtPosition(proto, _coords));
        await Pair.RunTicksSync(2);
        return uid;
    }

    private Entity<AquariumDomeComponent> Dome(EntityUid body)
    {
        var dome = SEntMan.System<SharedAquarianSystem>().GetDome(body);
        Assert.That(dome, Is.Not.Null, "The chassis has a dome.");
        return dome!.Value;
    }

    private EntityUid Limb(EntityUid body, string category)
    {
        return SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities
            .Single(o => SEntMan.GetComponent<OrganComponent>(o).Category == category);
    }

    private void Hurt(EntityUid uid, string type, float amount)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict[type] = amount;
        Damage.TryChangeDamage(uid, damage, ignoreResistances: true);
    }

    private EntityUid GiveMind(EntityUid body)
    {
        var mind = Minds.CreateMind(null, "Bubbles");
        Minds.TransferTo(mind, body);
        return mind;
    }

    private EntityUid? OwnedBy(EntityUid mind)
    {
        return SEntMan.GetComponent<MindComponent>(mind).OwnedEntity;
    }

    private void Use(EntityUid user, EntityUid used, EntityUid target)
    {
        Interaction.InteractUsing(user, used, target, SEntMan.GetComponent<TransformComponent>(target).Coordinates, checkCanInteract: false, checkCanUse: false);
    }

    private EntityUid InHand(EntityUid user, string proto)
    {
        var item = SEntMan.SpawnAtPosition(proto, _coords);
        Assert.That(SEntMan.System<Content.Server.Hands.Systems.HandsSystem>().TryPickupAnyHand(user, item), $"Picks up {proto}.");
        return item;
    }

    private void Fill(EntityUid vessel, string reagent, float amount)
    {
        Assert.That(Solutions.TryGetDrainableSolution(vessel, out var solution, out _));
        Solutions.RemoveAllSolution(solution!.Value);
        Solutions.TryAddReagent(solution.Value, reagent, amount);
    }

    [Test]
    public async Task FreshAquarianIsHealthy()
    {
        var body = await SpawnAquarian();
        await Pair.RunSeconds(20);

        await Server.WaitAssertion(() =>
        {
            var dome = Dome(body);
            Assert.Multiple(() =>
            {
                Assert.That(MobState.IsAlive(body));
                Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(FixedPoint2.Zero));
                Assert.That(Domes.GetWater(dome), Is.EqualTo(dome.Comp.FullWater).Within(0.1f), "Water does not disappear by itself.");
                Assert.That(SEntMan.GetComponent<AquarianChassisComponent>(body).WaterSpeed, Is.EqualTo(1f));
                Assert.That(SEntMan.HasComponent<Content.Shared.Traits.Assorted.UnrevivableComponent>(body), Is.False);
            });
        });
    }

    [Test]
    public async Task CrackedDomeLeaksUntilItIsWelded()
    {
        var body = await SpawnAquarian();
        var user = await SpawnAquarian();
        var welder = EntityUid.Invalid;
        var leaked = 0f;

        await Server.WaitAssertion(() =>
        {
            Hurt(Limb(body, "Head"), "Blunt", 30);
            Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(FixedPoint2.New(30)), "The body feels what happens to its head.");
        });
        await Pair.RunSeconds(8);

        await Server.WaitAssertion(() =>
        {
            leaked = Domes.GetWater(Dome(body));
            Assert.Multiple(() =>
            {
                Assert.That(leaked, Is.LessThan(97f).And.GreaterThan(85f));
                Assert.That(SEntMan.GetComponent<AquarianChassisComponent>(body).Leaking);
                Assert.That(SEntMan.EntityQuery<PuddleComponent>().Any(), "The water ends up on the floor.");
            });

            welder = InHand(user, "Welder");
            Assert.That(SEntMan.System<ItemToggleSystem>().TryActivate(welder, user));
            Use(user, welder, body);
        });
        await Pair.RunSeconds(10);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(FixedPoint2.Zero), "Welding goes on until the dents are gone.");
                Assert.That(Damage.GetTotalDamage(Limb(body, "Head")), Is.EqualTo(FixedPoint2.Zero));
                Assert.That(SEntMan.GetComponent<AquarianChassisComponent>(body).Leaking, Is.False);
            });
            leaked = Domes.GetWater(Dome(body));
        });
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() => Assert.That(Domes.GetWater(Dome(body)), Is.EqualTo(leaked).Within(0.1f), "A mended dome holds water."));
    }

    [Test]
    public async Task BurntWiresNeedCable()
    {
        var body = await SpawnAquarian();
        var user = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            Hurt(Limb(body, "Torso"), "Heat", 25);
            Use(user, InHand(user, "CableApcStack"), body);
        });
        await Pair.RunSeconds(7);
        await Server.WaitAssertion(() => Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(FixedPoint2.Zero)));
    }

    [Test]
    public async Task FishSuffocatesWithoutWaterAndCanBeRefilled()
    {
        var body = await SpawnAquarian();
        var user = await SpawnAquarian();
        await Server.WaitPost(() => Domes.Drain(Dome(body), body));
        await Pair.RunSeconds(11);

        await Server.WaitAssertion(() =>
        {
            var suffocation = Damage.GetTotalDamage(body);
            Assert.Multiple(() =>
            {
                Assert.That(suffocation, Is.InRange(FixedPoint2.New(32), FixedPoint2.New(48)));
                Assert.That(Dome(body).Comp.WaterLevel, Is.EqualTo(AquariumWaterLevel.None));
            });

            var bucket = InHand(user, "Bucket");
            Fill(bucket, "Water", 90);
            Use(user, bucket, body);
        });
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() => Assert.That(Domes.GetWater(Dome(body)), Is.EqualTo(90f).Within(0.1f)));

        await Pair.RunSeconds(30);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(FixedPoint2.Zero), "Fresh water lets the fish recover.");
            Domes.Drain(Dome(body), body);
        });

        await Pair.RunSeconds(56);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(MobState.IsDead(body));
                Assert.That(Dome(body).Comp.FishDead, "It suffocated, so there is nobody left to save and the dome stays on.");
            });
        });
    }

    [Test]
    public async Task SinkFillsTheDome()
    {
        var body = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            Domes.Drain(Dome(body), body);
            var sink = SEntMan.SpawnAtPosition("Sink", _coords);
            Fill(sink, "Water", 200);
            Interaction.InteractHand(body, sink);
        });
        await Pair.RunSeconds(6);
        await Server.WaitAssertion(() => Assert.That(Domes.GetWater(Dome(body)), Is.GreaterThan(100f)));
    }

    [Test]
    public async Task FishOutlivesItsChassis()
    {
        var body = await SpawnAquarian();
        var user = await SpawnAquarian();
        var spare = await SpawnAquarian("MobAquarianEmpty");
        var mind = EntityUid.Invalid;
        var dome = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            SEntMan.System<MetaDataSystem>().SetEntityName(body, "Marina");
            mind = GiveMind(body);
            dome = Dome(body);
            Assert.That(MobState.IsDead(spare), "An empty chassis is switched off.");
            Hurt(Limb(body, "Torso"), "Blunt", 190);
            Hurt(Limb(body, "LegLeft"), "Blunt", 20);
            Assert.That(MobState.IsDead(body));
        });
        await Pair.RunSeconds(4);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.System<SharedAquarianSystem>().GetDome(body), Is.Null, "The dome comes off the wreck.");
                Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(dome).FishDead, Is.False);
                Assert.That(OwnedBy(mind), Is.EqualTo(dome), "The player stays with the fish.");
                Assert.That(SEntMan.GetComponent<MetaDataComponent>(dome).EntityName, Does.Contain("Marina"));
            });

            Assert.That(SEntMan.System<Content.Server.Hands.Systems.HandsSystem>().TryPickupAnyHand(user, dome));
            Use(user, dome, spare);
        });
        await Pair.RunSeconds(7);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Dome(spare).Owner, Is.EqualTo(dome));
                Assert.That(MobState.IsAlive(spare));
                Assert.That(OwnedBy(mind), Is.EqualTo(spare), "The player is back in a body.");
                Assert.That(SEntMan.GetComponent<MetaDataComponent>(spare).EntityName, Is.EqualTo("Marina"));
                Assert.That(Damage.GetTotalDamage(spare), Is.LessThan(FixedPoint2.New(1)));
                Assert.That(SEntMan.HasComponent<Content.Shared.Traits.Assorted.UnrevivableComponent>(spare), Is.False);
            });
        });
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() => Assert.That(MobState.IsAlive(spare), "And it stays that way."));
    }

    [Test]
    public async Task ShatteredFishSurvivesInABeaker()
    {
        var body = await SpawnAquarian();
        var user = await SpawnAquarian();
        var mind = EntityUid.Invalid;
        var fish = EntityUid.Invalid;
        var beaker = EntityUid.Invalid;
        var shell = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            mind = GiveMind(body);
            fish = Dome(body);
            Hurt(Limb(body, "Head"), "Blunt", 70);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<AquariumDomeComponent>(fish);
            Assert.Multiple(() =>
            {
                Assert.That(comp.HasDome, Is.False);
                Assert.That(comp.FishDead, Is.False);
                Assert.That(MobState.IsDead(body), "The chassis does nothing without a fish.");
                Assert.That(OwnedBy(mind), Is.EqualTo(fish));
                Assert.That(Domes.TryMount((fish, comp), body), Is.False, "A bare fish does not go on a collar.");
            });

            beaker = SEntMan.SpawnAtPosition("LargeBeaker", _coords);
            Assert.That(Domes.TryEnterVessel((fish, comp), beaker), Is.False, "A dry beaker is no use.");
            Fill(beaker, "Water", 60);
            Assert.That(Domes.TryEnterVessel((fish, comp), beaker));
        });
        await Pair.RunSeconds(60);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(fish).FishDead, Is.False, "It lives on in the beaker.");
            SEntMan.DeleteEntity(beaker);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(fish), "Breaking the beaker does not delete the character.");
            Assert.That(OwnedBy(mind), Is.EqualTo(fish));

            shell = SEntMan.SpawnAtPosition("AquarianDomeEmpty", _coords);
            Fill(shell, "Water", 100);
            var comp = SEntMan.GetComponent<AquariumDomeComponent>(fish);
            Assert.That(Domes.TryRehouse((fish, comp), (shell, SEntMan.GetComponent<AquariumDomeShellComponent>(shell))));
            Assert.That(Domes.GetWater((fish, comp)), Is.EqualTo(100f).Within(0.1f));

            Damage.ClearAllDamage(Limb(body, "Head"));
            Assert.That(Domes.TryMount((fish, comp), body));
        });
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(MobState.IsAlive(body));
                Assert.That(OwnedBy(mind), Is.EqualTo(body));
                Assert.That(Dome(body).Comp.HasDome);
            });
        });
    }

    [Test]
    public async Task BareFishDiesOnTheFloorOrUnderTheKnife()
    {
        var left = await SpawnAquarian();
        var cut = await SpawnAquarian();
        var user = await SpawnAquarian();
        var fish = EntityUid.Invalid;
        var food = EntityUid.Invalid;
        var mind = EntityUid.Invalid;
        var sushi = 0;

        await Server.WaitAssertion(() =>
        {
            fish = Dome(left);
            food = Dome(cut);
            mind = GiveMind(cut);
            sushi = SEntMan.EntityQuery<MetaDataComponent>().Count(m => m.EntityPrototype?.ID == "FoodSushiAquarian");
            Domes.Shatter(Dome(left));
            Domes.Shatter(Dome(cut));
            Use(user, InHand(user, "KitchenKnife"), food);
        });
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(food).FishDead, "The knife kills the fish.");
                Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(food).Sliced);
                Assert.That(OwnedBy(mind), Is.EqualTo(food), "The remains are still somebody.");
                Assert.That(SEntMan.EntityQuery<MetaDataComponent>().Count(m => m.EntityPrototype?.ID == "FoodSushiAquarian"), Is.EqualTo(sushi + 2));
                Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(fish).FishDead, Is.False);
            });
        });
        await Pair.RunSeconds(50);
        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(fish).FishDead));
    }

    [Test]
    public async Task WaterCarriesFoodAndMedicineToTheFish()
    {
        var body = await SpawnAquarian();
        var water = 0f;
        var hunger = 0f;
        var satiation = SEntMan.System<SatiationSystem>();

        await Server.WaitAssertion(() =>
        {
            Hurt(body, "Poison", 20);
            Hurt(Limb(body, "Torso"), "Blunt", 15);
            var dome = Dome(body);
            water = Domes.GetWater(dome);
            Entity<SatiationComponent> food = (body, SEntMan.GetComponent<SatiationComponent>(body));
            satiation.SetValue(food, Hunger, 50f);
            hunger = satiation.GetValueOrNull((body, SEntMan.GetComponent<SatiationComponent>(body)), Hunger) ?? 0f;
            Assert.That(Solutions.TryGetSolution(dome.Owner, DomeSolution, out var solution, out _));
            Solutions.TryAddReagent(solution!.Value, "Dylovene", 10);
            Solutions.TryAddReagent(solution.Value, "Nutriment", 5);
            Solutions.TryAddReagent(solution.Value, "Bicaridine", 5);
        });
        await Pair.RunSeconds(20);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Damage.GetAllDamage(body).DamageDict["Poison"], Is.LessThan(FixedPoint2.New(12)), "Medicine heals the fish.");
                Assert.That(Damage.GetAllDamage(body).DamageDict["Blunt"], Is.EqualTo(FixedPoint2.New(15)), "But not the metal.");
                Assert.That(satiation.GetValueOrNull((body, SEntMan.GetComponent<SatiationComponent>(body)), Hunger), Is.GreaterThan(hunger), "Food feeds the fish.");
                Assert.That(Domes.GetWater(Dome(body)), Is.EqualTo(water).Within(0.1f), "And the water is not digested.");
            });
        });
    }

    /// <summary>
    /// The usual way is to bleed out, and there is no blood here.
    /// </summary>
    [Test]
    public async Task SuicideKills()
    {
        var body = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            SEntMan.EventBus.RaiseLocalEvent(body, new SuicideEvent(body));
            Assert.That(MobState.IsDead(body));
        });
    }

    [Test]
    public async Task EmpParalyzes()
    {
        var body = await SpawnAquarian();
        await Server.WaitPost(() => SEntMan.System<EmpSystem>().EmpPulse(_coords, 2f, 100f, TimeSpan.FromSeconds(5)));
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<StunnedComponent>(body)));
        await Pair.RunSeconds(8);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<StunnedComponent>(body), Is.False);
            Assert.That(MobState.IsAlive(body));
        });
    }

    [Test]
    public async Task ColdWaterSlowsTheFishDown()
    {
        var body = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Solutions.TryGetSolution(Dome(body).Owner, DomeSolution, out var solution, out _));
            Solutions.SetTemperature(solution!.Value, 250f);
        });
        await Pair.RunSeconds(2.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<AquarianChassisComponent>(body).WaterSpeed, Is.LessThan(1f));
            Assert.That(SEntMan.GetComponent<MovementSpeedModifierComponent>(body).SprintSpeedModifier, Is.LessThan(1f));
        });
        await Pair.RunSeconds(30);
        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<AquarianChassisComponent>(body).WaterSpeed, Is.EqualTo(1f), "The water warms up again."));
    }

    [Test]
    public async Task HatsFitButHelmetsDoNot()
    {
        var body = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            var inventory = SEntMan.System<InventorySystem>();
            Assert.Multiple(() =>
            {
                Assert.That(inventory.HasSlot(body, "mask"), Is.False);
                Assert.That(inventory.HasSlot(body, "eyes"), Is.False);
                foreach (var hat in new[] { "ClothingHeadHatTophat", "ClothingHeadHatChef", "ClothingHeadHatBeret" })
                    Assert.That(inventory.CanEquip(body, SEntMan.SpawnAtPosition(hat, _coords), "head", out _), $"{hat} fits.");
                foreach (var helmet in new[] { "ClothingHeadHelmetBasic", "ClothingHeadHelmetEVA", "ClothingHeadHelmetHardsuitSecurity", "ClothingHeadHelmetFire", "ClothingHeadHelmetBombSuit" })
                    Assert.That(inventory.CanEquip(body, SEntMan.SpawnAtPosition(helmet, _coords), "head", out _), Is.False, $"{helmet} does not fit.");
            });

            // Starting gear is forced on, so a helmet has to be moved out of the way.
            SEntMan.System<StationSpawningSystem>().EquipStartingGear(body, SEntMan.EntitySysManager.DependencyCollection.Resolve<IPrototypeManager>().Index(OfficerGear));
            Assert.That(inventory.TryGetSlotEntity(body, "jumpsuit", out _) || inventory.TryGetSlotEntity(body, "shoes", out _), "The gear is on.");
            if (inventory.TryGetSlotEntity(body, "head", out var worn))
                Assert.That(inventory.CanEquip(body, worn.Value, "head", out _, assumeEmpty: true), "No helmet is left on the dome.");
        });
    }

    [Test]
    public async Task HeadComesOffWithoutTakingTheDomeAlong()
    {
        var body = await SpawnAquarian();
        var mind = EntityUid.Invalid;
        var dome = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            mind = GiveMind(body);
            dome = Dome(body);
            SEntMan.System<DetachableOrganSystem>().Detach(Limb(body, "Head"));
        });
        await Pair.RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(MobState.IsDead(body));
                Assert.That(SEntMan.GetComponent<OrganComponent>(dome).Body, Is.Null, "The dome does not stay in the severed head.");
                Assert.That(SEntMan.GetComponent<AquariumDomeComponent>(dome).FishDead, Is.False);
                Assert.That(OwnedBy(mind), Is.EqualTo(dome));
            });
        });
    }

    [Test]
    public async Task GibbingLeavesTheDome()
    {
        var body = await SpawnAquarian();
        var mind = EntityUid.Invalid;
        var dome = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            mind = GiveMind(body);
            dome = Dome(body);
            SEntMan.System<GibbingSystem>().Gib(body);
        });
        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(dome));
            Assert.That(OwnedBy(mind), Is.EqualTo(dome));
        });
    }

    [Test]
    public async Task RejuvenationRestoresEverything()
    {
        var body = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            Domes.Shatter(Dome(body));
            Hurt(Limb(body, "Torso"), "Blunt", 50);
        });
        await Pair.RunSeconds(1);
        await Server.WaitPost(() => SEntMan.EventBus.RaiseLocalEvent(body, new RejuvenateEvent()));
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(MobState.IsAlive(body));
                Assert.That(Domes.GetWater(Dome(body)), Is.EqualTo(100f).Within(0.1f));
                Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(FixedPoint2.Zero), Damage.GetAllDamage(body).ToString());
            });
        });
    }

    [Test]
    public async Task CloneAndPolymorphKeepWater()
    {
        var body = await SpawnAquarian();
        EntityUid? clone = null;
        EntityUid? monkey = null;
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<CloningSystem>().TryCloning(body, SEntMan.System<SharedTransformSystem>().GetMapCoordinates(body), "CloningPod", out clone));
            monkey = SEntMan.System<PolymorphSystem>().PolymorphEntity(body, "Monkey");
            Assert.That(monkey, Is.Not.Null);
        });
        await Pair.RunSeconds(10);
        await Server.WaitAssertion(() =>
        {
            Assert.That(MobState.IsAlive(clone!.Value));
            Assert.That(Domes.GetWater(Dome(clone.Value)), Is.EqualTo(100f).Within(0.1f));
            SEntMan.System<PolymorphSystem>().Revert(monkey!.Value);
        });
        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(MobState.IsAlive(body));
            Assert.That(Domes.GetWater(Dome(body)), Is.EqualTo(100f).Within(0.1f));
        });
    }

    [Test]
    public async Task OnlyTheFishFitsAndOnlyOnAChassis()
    {
        var empty = await SpawnAquarian("MobAquarianEmpty");
        var body = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            var containers = SEntMan.System<Robust.Shared.Containers.SharedContainerSystem>();
            var brain = SEntMan.SpawnAtPosition("OrganHumanBrain", _coords);
            var human = SEntMan.SpawnAtPosition("MobHuman", _coords);
            var dome = Dome(body);
            Domes.Unmount(dome, body);
            var mmi = SEntMan.SpawnAtPosition("MMI", _coords);

            Assert.Multiple(() =>
            {
                Assert.That(containers.Insert(brain, SEntMan.GetComponent<BodyComponent>(empty).Organs!), Is.False, "No human brain in a chassis.");
                Assert.That(containers.Insert(dome.Owner, SEntMan.GetComponent<BodyComponent>(human).Organs!), Is.False, "No fish in a human head.");
                Assert.That(containers.CanInsert(dome.Owner, containers.GetContainer(mmi, "brain_slot")), "The dome fits an MMI.");
            });
            Domes.Shatter(dome);
            Assert.That(containers.CanInsert(dome.Owner, containers.GetContainer(mmi, "brain_slot")), Is.False, "A bare fish does not.");
        });
    }

    [Test]
    public async Task WreckNeedsWeldingBeforeItTakesADome()
    {
        var body = await SpawnAquarian();
        var wreck = await SpawnAquarian("MobAquarianEmpty");
        var user = await SpawnAquarian();
        var dome = EntityUid.Invalid;
        var head = EntityUid.Invalid;
        var before = FixedPoint2.Zero;

        await Server.WaitAssertion(() =>
        {
            dome = Dome(body);
            Domes.Unmount(dome, body);
            head = Limb(wreck, "Head");
            Hurt(head, "Blunt", 70);
            Hurt(Limb(wreck, "Torso"), "Blunt", 190);
            var loose = new Entity<AquariumDomeComponent>(dome, SEntMan.GetComponent<AquariumDomeComponent>(dome));
            Assert.That(Domes.TryMount(loose, wreck), Is.False, "The dome would shatter at once.");

            Damage.HealEvenly(head, -70, "Brute");
            Hurt(Limb(wreck, "LegLeft"), "Blunt", 20);
            Assert.That(Domes.TryMount(loose, wreck));
            Assert.That(MobState.IsDead(wreck), "Still too damaged.");
            before = Damage.GetTotalDamage(wreck);

            var welder = InHand(user, "WelderIndustrial");
            Assert.That(SEntMan.System<ItemToggleSystem>().TryActivate(welder, user));
            Use(user, welder, wreck);
        });
        await Pair.RunSeconds(12);
        await Server.WaitAssertion(() =>
        {
            Assert.That(MobState.IsDead(wreck), Is.False, $"Welding brings it back, {before} before and {Damage.GetTotalDamage(wreck)} after.");
            Assert.That(Dome(wreck).Owner, Is.EqualTo(dome));
        });
    }

    [Test]
    public async Task OnlyWaterVesselsAreUsedOnTheFish()
    {
        var body = await SpawnAquarian();
        var user = await SpawnAquarian();
        var bare = await SpawnAquarian();
        var other = await SpawnAquarian();
        await Server.WaitAssertion(() =>
        {
            var doAfters = SEntMan.GetComponent<Content.Shared.DoAfter.DoAfterComponent>(user).DoAfters;
            Domes.Drain(Dome(user), user);

            foreach (var proto in new[] { "KitchenReagentGrinder", "WeldingFuelTankFull" })
            {
                Interaction.InteractHand(user, SEntMan.SpawnAtPosition(proto, _coords));
                Assert.That(doAfters, Is.Empty, $"{proto} is not a source of water.");
            }

            Use(user, InHand(user, "Soap"), body);
            Assert.That(doAfters.Values.Any(d => d.Args.Event is AquarianPourDoAfterEvent), Is.False, "Soap is not a vessel.");

            Interaction.InteractHand(user, SEntMan.SpawnAtPosition("WaterTankFull", _coords));
            Assert.That(doAfters.Values.Any(d => d.Args.Event is AquarianPourDoAfterEvent), "A water tank is one.");

            var fish = Dome(bare);
            var taken = Dome(other);
            Domes.Shatter(fish);
            Domes.Unmount(taken, other);
            Assert.That(Domes.TryEnterVessel(fish, taken), Is.False, "Another fish lives in there.");
        });
    }
}
