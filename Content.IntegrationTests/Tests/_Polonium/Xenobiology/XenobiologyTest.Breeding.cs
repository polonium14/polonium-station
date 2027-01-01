#pragma warning disable RA0002 // The tests shorten waiting times and take chance out of the picture.
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Xenobiology;
using Content.Server.Ghost.Roles.Components;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Xenobiology;

/// <summary>
/// Feeding by machine, ageing and special breeds.
/// </summary>
public sealed partial class XenobiologyTest
{
    private const string Person = "MobSlimePerson";
    private static readonly ProtoId<DamageTypePrototype> Heat = "Heat";

    [SidedDependency(Side.Server)] private readonly XenoSlimeAgeingSystem _ageing = default!;
    [SidedDependency(Side.Server)] private readonly SlimeFeederSystem _feeder = default!;

    private Entity<SlimeFeederComponent> SpawnFeeder(EntityCoordinates coords, int cubes, SlimeFeederMode mode)
    {
        var uid = SEntMan.SpawnEntity("SlimeFeeder", coords);
        _power.SetNeedsPower(uid, false);
        var container = _container.GetContainer(uid, SlimeFeederComponent.CubeContainer);
        for (var i = 0; i < cubes; i++)
        {
            Assert.That(_container.Insert(SEntMan.SpawnEntity("MonkeyCube", coords), container));
        }

        var comp = SEntMan.GetComponent<SlimeFeederComponent>(uid);
        _feeder.SetMode((uid, comp), mode);
        return (uid, comp);
    }

    private int CountCubes(EntityUid feeder)
    {
        return _container.GetContainer(feeder, SlimeFeederComponent.CubeContainer).Count;
    }

    private void SetAgeingChance(EntityUid slime, float chance)
    {
        SEntMan.GetComponent<XenoSlimeAgeingComponent>(slime).Chance = chance;
    }

    private Entity<XenoSlimeComponent> SpawnAdult(EntityCoordinates coords, string breed = "Grey")
    {
        var slime = SpawnSlime(coords);
        _slimes.SetBreed(slime, breed);
        _slimes.SetStage(slime, XenoSlimeStage.Adult);
        return slime;
    }

    [Test]
    public async Task FeederKeepsSlimesFedWithoutLettingThemGrow()
    {
        var coords = await CreateFloor(6);
        Entity<SlimeFeederComponent> feeder = default;
        Entity<XenoSlimeComponent> near = default, far = default, docile = default;
        await Server.WaitPost(() =>
        {
            feeder = SpawnFeeder(coords, 10, SlimeFeederMode.Maintain);
            feeder.Comp.FeedDelay = TimeSpan.FromSeconds(0.5);
            near = SpawnSlime(coords.Offset(new Vector2(1f, 0f)));
            far = SpawnSlime(coords.Offset(new Vector2(4.5f, 0f)));
            docile = SpawnSlime(coords.Offset(new Vector2(0f, 1f)));
            docile.Comp.Docile = true;
            Feed(near, 20f);
            Feed(far, 20f);
        });
        await Pair.RunSeconds(15);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_slimes.GetHunger(near), Is.GreaterThan(60f), "The feeder has to feed the slime next to it.");
            Assert.That(near.Comp.Stage, Is.EqualTo(XenoSlimeStage.Baby), "Maintained slimes must not grow up.");
            Assert.That(_slimes.GetHunger(far), Is.LessThan(25f), "This slime is out of reach.");
            Assert.That(CountCubes(feeder), Is.EqualTo(8), "Every cube has to be used in full.");
        });
    }

    [Test]
    public async Task FeederBreedsSlimesUpToALimit()
    {
        var coords = await CreateFloor();
        Entity<SlimeFeederComponent> feeder = default;
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitPost(() =>
        {
            feeder = SpawnFeeder(coords, 10, SlimeFeederMode.Breed);
            feeder.Comp.BreedLimit = 2;
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            slime = SpawnSlime(coords.Offset(new Vector2(1f, 0f)));
            Feed(slime, 80f);
            Assert.That(_feeder.TryFeed(feeder));
            Assert.That(_slimes.GetHunger(slime), Is.GreaterThanOrEqualTo(slime.Comp.GrowthHunger));
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Stage, Is.EqualTo(XenoSlimeStage.Adult));
            SpawnSlime(coords.Offset(new Vector2(0f, 1f)));
            var cubes = CountCubes(feeder);
            Assert.That(_feeder.TryFeed(feeder), Is.False, "The pen is full.");
            Assert.That(CountCubes(feeder), Is.EqualTo(cubes));

            SEntMan.DeleteEntity(feeder);
            Assert.That(Count("MonkeyCube"), Is.EqualTo(cubes), "The cubes have to fall out of a destroyed machine.");
        });
    }

    [Test]
    public async Task SlimesGrowOldBeforeTheySplit()
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitPost(() =>
        {
            slime = SpawnAdult(coords);
            SetAgeingChance(slime, 1f);
            Feed(slime, slime.Comp.SplitHunger + 5f);
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Stage, Is.EqualTo(XenoSlimeStage.Old));
            Assert.That(slime.Comp.Extracts, Is.EqualTo(4));
            Assert.That(_slimes.GetHunger(slime), Is.LessThan(slime.Comp.SplitHunger), "Growing older has to cost hunger.");
            Hurt(slime, 120);
            Assert.That(_mobState.IsAlive(slime), "An old slime is tougher.");

            SetAgeingChance(slime, 0f);
            Feed(slime, slime.Comp.SplitHunger + 5f);
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime));
            var offspring = AllSlimes();
            Assert.That(offspring, Has.Count.InRange(4, 6));
            Assert.That(offspring.All(child => child.Comp.Stage == XenoSlimeStage.Baby && child.Comp.Extracts == 1));
        });
    }

    [Test]
    public async Task ElderSplitsWhenNoGhostWantsIt()
    {
        var coords = await CreateFloor();
        var slime = await SpawnElder(coords);
        await Server.WaitPost(() => SEntMan.GetComponent<XenoSlimeAgeingComponent>(slime).PersonOfferDuration = TimeSpan.FromSeconds(4));
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Extracts, Is.EqualTo(8));
            Assert.That(SEntMan.HasComponent<GhostRoleComponent>(slime), "Ghosts have to be asked first.");
        });
        await Pair.RunSeconds(9);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime));
            Assert.That(AllSlimes(), Has.Count.InRange(6, 8));
            Assert.That(Count(Person), Is.Zero);
        });
    }

    [Test]
    public async Task DeadElderIsNotOfferedToGhosts()
    {
        var coords = await CreateFloor();
        var slime = await SpawnElder(coords);
        await Pair.RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<GhostRoleComponent>(slime));
            Kill(slime);
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<GhostRoleComponent>(slime), Is.False);
            Assert.That(SEntMan.HasComponent<GhostTakeoverAvailableComponent>(slime), Is.False);
        });
    }

    [Test]
    public async Task ElderWithAPlayerBecomesASlimePerson()
    {
        var coords = await CreateFloor();
        var slime = await SpawnElder(coords);
        EntityUid mind = default;
        await Pair.RunSeconds(3);

        // A ghost takes the role.
        await Server.WaitPost(() =>
        {
            var minds = SEntMan.System<SharedMindSystem>();
            mind = minds.CreateMind(ServerSession!.UserId, "Test");
            minds.TransferTo(mind, slime);
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime));
            Assert.That(Count(Person), Is.EqualTo(1));
            var body = SEntMan.GetComponent<MindComponent>(mind).OwnedEntity;
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(body!.Value).EntityPrototype?.ID, Is.EqualTo(Person));
        });
    }

    private async Task<Entity<XenoSlimeComponent>> SpawnElder(EntityCoordinates coords)
    {
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitAssertion(() =>
        {
            slime = SpawnAdult(coords);
            var ageing = SEntMan.GetComponent<XenoSlimeAgeingComponent>(slime);
            Assert.That(_ageing.TryGrowOlder((slime, slime.Comp, ageing)));
            Assert.That(_ageing.TryGrowOlder((slime, slime.Comp, ageing)));
            Assert.That(slime.Comp.Stage, Is.EqualTo(XenoSlimeStage.Elder));
            Assert.That(_ageing.TryGrowOlder((slime, slime.Comp, ageing)), Is.False, "There is nothing after an elder.");
            Feed(slime, slime.Comp.SplitHunger + 20f);
        });
        return slime;
    }

    private void Hurt(EntityUid uid, int heat)
    {
        var damage = new DamageSpecifier(SProtoMan.Index(Heat), heat);
        SEntMan.System<DamageableSystem>().TryChangeDamage(uid, damage, true);
    }

    [Test]
    [TestCase("Red", "Crimson")]
    [TestCase("Pink", "DarkGrey")]
    [TestCase("Gold", "Cobalt")]
    [TestCase("Green", "DarkGreen")]
    public async Task SpecialMutationChangesAllTheOffspring(string from, string to)
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitAssertion(() =>
        {
            slime = SpawnAdult(coords, from);
            Assert.That(slime.Comp.SpecialMutation, Is.Null);
            switch (to)
            {
                case "Crimson":
                    Hurt(slime, 30);
                    Assert.That(slime.Comp.SpecialMutation, Is.Null);
                    SEntMan.System<SlimeSpecialMutationSystem>().Update(slime);
                    Hurt(slime, 30);
                    Assert.That(_mobState.IsAlive(slime));
                    break;
                case "DarkGrey":
                    var item = SEntMan.SpawnEntity("FoodHivelordRemainsInert", coords);
                    var user = SEntMan.SpawnEntity(Human, coords);
                    SEntMan.EventBus.RaiseLocalEvent(slime, new InteractUsingEvent(user, item, slime, coords));
                    break;
                case "Cobalt":
                    var generator = SEntMan.SpawnEntity("GravityGeneratorMini", coords.Offset(new Vector2(2f, 0f)));
                    _power.SetNeedsPower(generator, false);
                    break;
                case "DarkGreen":
                    var grid = SEntMan.GetComponent<TransformComponent>(slime).GridUid!.Value;
                    var grass = new Tile(Server.ResolveDependency<ITileDefinitionManager>()["FloorGrass"].TileId);
                    for (var x = -3; x <= 3; x++)
                    {
                        for (var y = -3; y <= 3; y++)
                        {
                            _map.SetTile(grid, SEntMan.GetComponent<MapGridComponent>(grid), new Vector2i(x, y), grass);
                        }
                    }

                    Assert.That(_latch.TryStartLatch(slime, SpawnVictim(Monkey, coords)));
                    break;
            }
        });
        for (var i = 0; i < 30 && slime.Comp.SpecialMutation == null; i++)
        {
            await Pair.RunSeconds(1);
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.SpecialMutation?.Id, Is.EqualTo(to));
            Feed(slime, slime.Comp.SplitHunger + 5f);
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime));
            var offspring = AllSlimes();
            Assert.That(offspring, Has.Count.GreaterThanOrEqualTo(2));
            Assert.That(offspring.Select(child => child.Comp.Breed.Id), Is.All.EqualTo(to));
        });
    }

    [Test]
    public async Task SpecialMutationIsNotLostToThePerfectOne()
    {
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            var slime = SpawnAdult(coords, "Red");
            slime.Comp.MutationChance = 1f;
            Hurt(slime, 60);
            Assert.That(slime.Comp.SpecialMutation?.Id, Is.EqualTo("Crimson"));
            Feed(slime, slime.Comp.SplitHunger + 5f);
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            var breeds = AllSlimes().Select(child => child.Comp.Breed.Id).ToList();
            Assert.That(breeds, Has.Count.GreaterThanOrEqualTo(2));
            Assert.That(breeds, Has.Exactly(1).EqualTo("Rainbow"));
            Assert.That(breeds, Has.Exactly(breeds.Count - 1).EqualTo("Crimson"));
        });
    }
}
