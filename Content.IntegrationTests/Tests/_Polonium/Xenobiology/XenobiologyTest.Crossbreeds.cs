#pragma warning disable RA0002 // The tests shorten waiting times.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Xenobiology;
using Content.Server._Polonium.Xenobiology.Crossbreeds;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Nutrition;
using Content.Shared.StatusEffectNew;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Xenobiology;

/// <summary>
/// The slime compressor and the crossbreeds that come out of it. Errors in the log of the server fail the tests as well.
/// </summary>
public sealed partial class XenobiologyTest
{
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly EntProtoId NoSlip = "StatusEffectXenoNoSlip";

    [SidedDependency(Side.Server)] private readonly DamageableSystem _damageable = default!;
    [SidedDependency(Side.Server)] private readonly MobThresholdSystem _thresholds = default!;
    [SidedDependency(Side.Server)] private readonly SharedHandsSystem _hands = default!;
    [SidedDependency(Side.Server)] private readonly SharedInteractionSystem _interaction = default!;
    [SidedDependency(Side.Server)] private readonly SharedMindSystem _mind = default!;
    [SidedDependency(Side.Server)] private readonly SharedTransformSystem _transform = default!;
    [SidedDependency(Side.Server)] private readonly SlimeCompressorSystem _compressor = default!;
    [SidedDependency(Side.Server)] private readonly StatusEffectsSystem _status = default!;
    [SidedDependency(Side.Server)] private readonly XenoSlimeTraitSystem _trait = default!;

    /// <summary>
    /// Makes a small floor of its own for every crossbreed, far enough apart for them not to disturb one another.
    /// </summary>
    private async Task<List<(EntityUid Cross, EntityUid User, string Id)>> SpawnFamily(string family)
    {
        var map = await Pair.CreateTestMap();
        var list = new List<(EntityUid, EntityUid, string)>();
        await Server.WaitAssertion(() =>
        {
            foreach (var id in SProtoMan.Index<SlimeCrossFamilyPrototype>(family).Crosses.Values)
            {
                var grid = _map.CreateGridEntity(map.MapId);
                Lay(grid, 4);
                _transform.SetWorldPosition(grid, new Vector2(200f * (list.Count + 1), 0f));

                var coords = new EntityCoordinates(grid, new Vector2(0.5f, 0.5f));
                var user = SEntMan.SpawnEntity(Human, coords);
                var cross = SEntMan.SpawnEntity(id, coords);
                Assert.That(_hands.TryPickupAnyHand(user, cross), $"{id} does not fit in a hand.");
                list.Add((cross, user, id));
            }
        });
        return list;
    }

    private void AddPlasma(EntityUid cross, FixedPoint2 amount)
    {
        Assert.That(_solution.TryGetSolution(cross, "extract", out var solution));
        Assert.That(_solution.TryAddReagent(solution!.Value, "Plasma", amount));
    }

    [Test]
    public async Task EveryCrossbreedHasARecipeOfItsOwn()
    {
        await Server.WaitAssertion(() =>
        {
            var breeds = SProtoMan.EnumeratePrototypes<SlimeBreedPrototype>().Where(breed => breed.Tier < 6).Select(breed => breed.ID).ToList();
            var families = SProtoMan.EnumeratePrototypes<SlimeCrossFamilyPrototype>().ToList();
            Assert.That(families, Has.Count.EqualTo(14));
            Assert.That(families.Select(family => family.Breed).Distinct().Count(), Is.EqualTo(families.Count));

            var results = new HashSet<EntProtoId>();
            foreach (var family in families)
            {
                foreach (var breed in breeds)
                {
                    var result = _compressor.GetResult([breed, family.Breed, family.Breed]);
                    Assert.That(result, Is.Not.Null, $"{family.ID} has no {breed} crossbreed.");
                    Assert.That(results.Add(result!.Value), $"{result} has two recipes.");
                    Assert.That(SProtoMan.Index(result.Value).TryGetComponent<SlimeCrossComponent>(out var cross, SEntMan.ComponentFactory));
                    Assert.That(cross!.Family.Id, Is.EqualTo(family.ID));
                }
            }

            Assert.That(_compressor.GetResult(["Grey", "Orange", "Purple"]), Is.Null);
        });
    }

    [Test]
    public async Task CompressorTurnsThreeAdultSlimesIntoACrossbreed()
    {
        var coords = await CreateFloor();
        Entity<SlimeCompressorComponent> compressor = default!;
        await Server.WaitAssertion(() =>
        {
            var uid = SEntMan.SpawnEntity("SlimeCompressor", coords);
            _power.SetNeedsPower(uid, false);
            compressor = (uid, SEntMan.GetComponent<SlimeCompressorComponent>(uid));
            compressor.Comp.BonusChance = 0f;

            Assert.That(_compressor.TryInsert(compressor, SpawnSlime(coords)), Is.Not.Null, "Babies are too small.");
            var dead = SpawnAdult(coords);
            Kill(dead);
            Assert.That(_compressor.TryInsert(compressor, dead), Is.Not.Null);

            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Orange")), Is.Null);
            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Blue")), Is.Null);
            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Red")), Is.Not.Null, "Nothing comes out of these.");
            Assert.That(compressor.Comp.Remaining, Is.EqualTo(TimeSpan.Zero));
            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Orange")), Is.Null);
            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Orange")), Is.Not.Null, "It is full.");
            compressor.Comp.Remaining = TimeSpan.FromSeconds(1);
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Count("SlimeCrossBurningBlue"), Is.EqualTo(1));
            Assert.That(_container.GetContainer(compressor, SlimeCompressorComponent.SlimeContainer).Count, Is.Zero);
        });
    }

    [Test]
    public async Task PlayersAreNotLockedInMachinesForSlimes()
    {
        var coords = await CreateFloor();
        Entity<SlimeCompressorComponent> compressor = default!;
        EntityUid slime = default;
        await Server.WaitAssertion(() =>
        {
            var uid = SEntMan.SpawnEntity("SlimeCompressor", coords);
            _power.SetNeedsPower(uid, false);
            compressor = (uid, SEntMan.GetComponent<SlimeCompressorComponent>(uid));
            slime = SpawnAdult(coords, "Blue");
            Assert.That(_compressor.TryInsert(compressor, slime), Is.Null);
            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Orange")), Is.Null);
            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Orange")), Is.Null);
            _mind.TransferTo(_mind.CreateMind(null), slime);
            compressor.Comp.Remaining = TimeSpan.FromSeconds(1);
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime), Is.False, "The machine used up a slime with a player in it.");
            Assert.That(_container.IsEntityInContainer(slime), Is.False);

            Assert.That(_compressor.TryInsert(compressor, SpawnAdult(coords, "Red")), Is.Null);
            var walk = new ContainerRelayMovementEntityEvent(slime);
            SEntMan.EventBus.RaiseLocalEvent(compressor, ref walk);
            Assert.That(_container.GetContainer(compressor, SlimeCompressorComponent.SlimeContainer).Count, Is.Zero);
        });
    }

    [Test]
    public async Task SummonedAnimalStaysOnceAPlayerIsInIt()
    {
        var coords = await CreateFloor();
        EntityUid user = default, cross = default;
        SlimeDeployerComponent deployer = default!;
        await Server.WaitAssertion(() =>
        {
            user = SEntMan.SpawnEntity(Human, coords);
            cross = SEntMan.SpawnEntity("SlimeCrossStabilizedGold", coords);
            deployer = SEntMan.GetComponent<SlimeDeployerComponent>(cross);
            deployer.Delay = TimeSpan.FromSeconds(0.1);
            Assert.That(_hands.TryPickupAnyHand(user, cross));
            _interaction.InteractDoAfter(user, cross, null, coords.Offset(new Vector2(1f, 0f)), true);
        });

        await Pair.RunSeconds(1);
        EntityUid animal = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(deployer.Placed, Has.Count.EqualTo(1));
            animal = deployer.Placed[0];
            _mind.TransferTo(_mind.CreateMind(null), animal);
            _interaction.InteractDoAfter(user, cross, animal, coords, true);
        });

        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() => Assert.That(SEntMan.Deleted(animal), Is.False));
    }

    [Test]
    [TestCase("Burning")]
    [TestCase("Charged")]
    [TestCase("Chilling")]
    public async Task EveryActivatedCrossbreedWorksOnce(string family)
    {
        var crosses = await SpawnFamily(family);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                _interaction.UseInHandInteraction(user, cross, false, false);
                Assert.That(SEntMan.HasComponent<SlimeActivatingCrossComponent>(cross), Is.False, $"{id} works without plasma.");
                AddPlasma(cross, 10);
            }
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                _interaction.UseInHandInteraction(user, cross, false, false);
                Assert.That(SEntMan.HasComponent<SlimeActivatingCrossComponent>(cross), $"{id} did not start.");
            }
        });

        await Pair.RunSeconds(12);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, _, id) in crosses)
            {
                Assert.That(SEntMan.Deleted(cross), $"{id} was not used up.");
            }
        });
    }

    [Test]
    public async Task EveryRegenerativeCrossbreedHeals()
    {
        var crosses = await SpawnFamily("Regenerative");
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, _) in crosses)
            {
                _damageable.TryChangeDamage(user, new DamageSpecifier(SProtoMan.Index(Blunt), 40), true);
                SEntMan.GetComponent<SlimeAppliedCrossComponent>(cross).Delay = TimeSpan.FromSeconds(0.1);
                _interaction.InteractDoAfter(user, cross, user, SEntMan.GetComponent<TransformComponent>(user).Coordinates, true);
            }
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                Assert.That(SEntMan.Deleted(cross), $"{id} was not used up.");

                // Some of them turn the patient into someone else, whose damage is kept there.
                if (SEntMan.EntityExists(user))
                {
                    Assert.That(
                        _damageable.GetAllDamage(user).DamageDict.GetValueOrDefault(Blunt),
                        Is.LessThan(FixedPoint2.New(40)),
                        $"{id} did not heal.");
                }
            }
        });
    }

    [Test]
    public async Task EveryIndustrialCrossbreedMakesThings()
    {
        var crosses = await SpawnFamily("Industrial");
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, _, id) in crosses)
            {
                var producer = SEntMan.GetComponent<SlimeProducerComponent>(cross);
                producer.Delay = TimeSpan.FromSeconds(0.5);
                AddPlasma(cross, producer.Cost);
                Assert.That(producer.ReadyAt, Is.Not.Null, $"{id} did not start.");
            }
        });

        await Pair.RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, _, id) in crosses)
            {
                Assert.That(SEntMan.GetComponent<SlimeProducerComponent>(cross).ReadyAt, Is.Null, $"{id} did not finish.");
            }

            Assert.That(Count("MonkeyCube"), Is.EqualTo(3));
            Assert.That(Count("SheetPlasma1"), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task EveryStabilizedCrossbreedWorksOnItsCarrier()
    {
        var crosses = await SpawnFamily("Stabilized");
        await Server.WaitAssertion(() =>
        {
            // None of them waits longer than half a minute, and nobody has time for that.
            foreach (var (cross, _, _) in crosses)
            {
                if (SEntMan.TryGetComponent<SlimeCharmComponent>(cross, out var charm))
                    charm.Interval = TimeSpan.FromSeconds(1);
            }
        });

        await Pair.RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                if (id == "SlimeCrossStabilizedBlue")
                {
                    Assert.That(_status.HasStatusEffect(user, NoSlip));
                    Assert.That(_hands.TryDrop(user, cross));
                }

                if (id is "SlimeCrossStabilizedCerulean" or "SlimeCrossStabilizedOil")
                    Kill(user);

                if (id == "SlimeCrossStabilizedRainbow")
                {
                    var damage = _thresholds.GetThresholdForState(user, MobState.Critical) + 10;
                    _damageable.TryChangeDamage(user, new DamageSpecifier(SProtoMan.Index(Blunt), damage), true);
                    Assert.That(_mobState.IsCritical(user));
                }

                if (id == "SlimeCrossStabilizedBluespace")
                    _damageable.TryChangeDamage(user, new DamageSpecifier(SProtoMan.Index(Blunt), 20), true);
            }
        });

        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                if (id == "SlimeCrossStabilizedBlue")
                    Assert.That(_status.HasStatusEffect(user, NoSlip), Is.False, "It should stop working once dropped.");

                if (id is "SlimeCrossStabilizedCerulean" or "SlimeCrossStabilizedOil" or "SlimeCrossStabilizedRainbow")
                    Assert.That(SEntMan.Deleted(cross), $"{id} did not save anyone.");

                if (id == "SlimeCrossStabilizedBluespace")
                    Assert.That(SEntMan.GetComponent<SlimeReflexCharmComponent>(cross).ReadyAt, Is.GreaterThan(TimeSpan.Zero));
            }
        });
    }

    [Test]
    public async Task EveryCookieWorksOnce()
    {
        var crosses = await SpawnFamily("Consuming");
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                var consuming = SEntMan.GetComponent<SlimeConsumingComponent>(cross);
                var coords = SEntMan.GetComponent<TransformComponent>(user).Coordinates;
                for (var i = 0; i < 5 && Count(consuming.Cookie) == 0; i++)
                {
                    _interaction.InteractUsing(user, SEntMan.SpawnEntity("FoodMealNachos", coords), cross, coords, false, false);
                }

                Assert.That(Count(consuming.Cookie), Is.EqualTo(consuming.Count), $"{id} made no cookies.");

                var cookie = SEntMan.SpawnEntity(consuming.Cookie, coords);
                var ev = new IngestedEvent(user, user, new Solution(), false, false);
                SEntMan.EventBus.RaiseLocalEvent(cookie, ref ev);
                Assert.That(SEntMan.GetComponent<SlimeCookieComponent>(cookie).Bitten);
            }
        });

        await Pair.RunSeconds(3);
    }

    [Test]
    public async Task EveryTraitCanBeGivenOnlyOnce()
    {
        var crosses = await SpawnFamily("Transformative");
        var slimes = new List<Entity<XenoSlimeComponent>>();
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                var coords = SEntMan.GetComponent<TransformComponent>(user).Coordinates;
                var slime = SpawnAdult(coords);
                slimes.Add(slime);
                _interaction.InteractDoAfter(user, cross, slime, coords, true);

                var trait = _trait.GetTrait(slime);
                if (id == "SlimeCrossTransformativeLightPink")
                    continue; // it changes nothing but this very slime

                Assert.That(trait, Is.Not.Null, $"{id} gave no trait.");
                Assert.That(_trait.SetTrait(slime, trait!), Is.False);
                SEntMan.GetComponent<XenoSlimeTraitComponent>(slime).NextEffects = TimeSpan.Zero;
            }
        });

        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, _, id) in crosses)
            {
                Assert.That(SEntMan.Deleted(cross), $"{id} was not used up.");
            }

            // The rainbow trait changes the breed every minute, and the time for that has just come.
            var rainbow = slimes.Single(slime => _trait.GetTrait(slime)?.ID == "Rainbow");
            Assert.That(rainbow.Comp.Breed.Id, Is.Not.EqualTo("Rainbow"));
        });
    }

    [Test]
    [TestCase("Blue")]
    [TestCase("Cerulean")]
    [TestCase("Pyrite")]
    public async Task TraitsChangeTheOffspring(string trait)
    {
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            var slime = SpawnAdult(coords, "Orange");
            slime.Comp.MutationChance = 0.99f;
            Assert.That(_trait.SetTrait(slime, SProtoMan.Index<SlimeTraitPrototype>(trait)));
            Feed(slime, 150f);
        });

        await Pair.RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            var children = AllSlimes();
            Assert.That(children, Has.Count.AtLeast(2), "The slime did not split.");
            Assert.That(children.All(child => _trait.GetTrait(child)?.ID == trait), "The trait is not passed on.");
            switch (trait)
            {
                case "Blue":
                    Assert.That(children.Any(child => child.Comp.Breed == "Orange"), "One child should be faithful.");
                    break;
                case "Cerulean":
                    Assert.That(children.Count(child => child.Comp.Stage == XenoSlimeStage.Adult), Is.EqualTo(2));
                    break;
                case "Pyrite":
                    Assert.That(children.All(child => child.Comp.Breed != "Rainbow"));
                    break;
            }
        });
    }

    [Test]
    [TestCase("Crystalline")]
    [TestCase("Warping")]
    public async Task EverythingSetUpOnTheFloorWorks(string family)
    {
        var crosses = await SpawnFamily(family);
        var placed = new List<EntityUid>();
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                SEntMan.GetComponent<SlimeDeployerComponent>(cross).Delay = TimeSpan.FromSeconds(0.1);
                _interaction.UseInHandInteraction(user, cross, false, false);
            }
        });

        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            foreach (var (cross, user, id) in crosses)
            {
                var prefix = family == "Crystalline" ? "XenoPylon" : "XenoRune";
                var name = prefix + id["SlimeCross".Length..][family.Length..];
                var uid = SEntMan.AllEntities<MetaDataComponent>().Single(ent => ent.Comp.EntityPrototype?.ID == name).Owner;
                placed.Add(uid);
                Assert.That(SEntMan.Deleted(cross), Is.EqualTo(family == "Crystalline"), $"{id} should be used up only by crystals.");

                if (SEntMan.TryGetComponent<SlimePylonComponent>(uid, out var pylon))
                    pylon.NextEffects = TimeSpan.Zero;

                if (SEntMan.TryGetComponent<SlimeRuneComponent>(uid, out var rune))
                {
                    if (rune.Touch)
                    {
                        _interaction.InteractHand(user, uid);
                    }
                    else
                    {
                        var ev = new StepTriggeredOffEvent(uid, user);
                        SEntMan.EventBus.RaiseLocalEvent(uid, ref ev);
                    }

                    Assert.That(rune.ReadyAt, Is.GreaterThan(TimeSpan.Zero), $"{name} did nothing.");
                }
            }
        });

        await Pair.RunSeconds(4);
    }

    [Test]
    public async Task RitualRunesTakeWhatLiesOnThem()
    {
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            var user = SEntMan.SpawnEntity(Human, coords);
            var rune = SEntMan.SpawnEntity("XenoRuneDarkPurple", coords);
            _interaction.InteractHand(user, rune);
            Assert.That(CountOres(), Is.Zero, "The rune needs plasma.");

            SEntMan.SpawnEntity("SheetPlasma10", coords);
            _interaction.InteractHand(user, rune);
            Assert.That(CountOres(), Is.EqualTo(1));

            var rebirth = SEntMan.SpawnEntity("XenoRuneGrey", coords.Offset(new Vector2(1f, 0f)));
            for (var i = 0; i < 8; i++)
            {
                _interaction.InteractHand(user, rebirth);
                Assert.That(AllSlimes(), Is.Empty);
                SEntMan.SpawnEntity("SlimeExtractOil", coords.Offset(new Vector2(1f, 0f)));
            }

            _interaction.InteractHand(user, rebirth);
            var slime = AllSlimes().Single();
            Assert.That(slime.Comp.Breed.Id, Is.EqualTo("Oil"));
            Assert.That(slime.Comp.Stage, Is.EqualTo(XenoSlimeStage.Adult));

            int CountOres()
            {
                return new[] { "SteelOre1", "GoldOre1", "SilverOre1", "PlasmaOre1", "UraniumOre1" }.Sum(Count);
            }
        });
    }

    [Test]
    public async Task TwinCrystalsTakeTheirUserToOneAnother()
    {
        var coords = await CreateFloor(5);
        await Server.WaitAssertion(() =>
        {
            var user = SEntMan.SpawnEntity(Human, coords);
            var first = SEntMan.SpawnEntity("XenoPylonBluespace", coords.Offset(new Vector2(-1f, 0f)));
            _interaction.InteractHand(user, first);
            Assert.That(Distance(user, first), Is.LessThan(1.5f), "There is nowhere to go yet.");

            var second = SEntMan.SpawnEntity("XenoPylonBluespace", coords.Offset(new Vector2(4f, 0f)));
            _interaction.InteractHand(user, first);
            Assert.That(Distance(user, second), Is.LessThan(1.5f));

            float Distance(EntityUid a, EntityUid b)
            {
                return (_transform.GetWorldPosition(a) - _transform.GetWorldPosition(b)).Length();
            }
        });
    }

    [Test]
    public async Task ReusableExtractsKeepReacting()
    {
        var coords = await CreateFloor();
        EntityUid recurring = default;
        await Server.WaitAssertion(() =>
        {
            recurring = SEntMan.SpawnEntity("SlimeCrossRecurringMetal", coords);
            SEntMan.GetComponent<SlimeRecurringExtractComponent>(recurring).NextUse = TimeSpan.Zero;

            // Three cubes make a slime, and then the extract has to rest.
            var user = SEntMan.SpawnEntity(Human, coords);
            var reproductive = SEntMan.SpawnEntity("SlimeCrossReproductiveOil", coords);
            for (var i = 0; i < 6; i++)
            {
                _interaction.InteractUsing(user, SEntMan.SpawnEntity("MonkeyCube", coords), reproductive, coords, false, false);
            }

            Assert.That(AllSlimes().Single().Comp.Breed.Id, Is.EqualTo("Oil"));

            var sustaining = SEntMan.SpawnEntity("SlimeCrossSelfSustainingMetal", coords);
            var extract = SEntMan.GetComponent<SlimeExtractComponent>(sustaining);
            Assert.That(SEntMan.System<SlimeExtractSystem>().TryActivate((sustaining, extract), extract.Reactions[0]));
        });

        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<SlimeExtractComponent>(recurring).Uses, Is.EqualTo(4));
        });
    }

    [Test]
    public async Task CrossbreedPotionsWork()
    {
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            var user = SEntMan.SpawnEntity(Human, coords);
            var slime = SpawnSlime(coords);

            Assert.That(Use("SlimePotionRevival", slime), Is.False, "It is alive.");
            Kill(slime);
            Assert.That(Use("SlimePotionRevival", slime));
            Assert.That(_mobState.IsAlive(slime));

            Assert.That(Use("SlimePotionOmnistabilizer", slime));
            Assert.That(slime.Comp.MutationChance, Is.Zero);
            Assert.That(Use("SlimePotionLove", slime));
            Assert.That(Use("SlimePotionLove", user), Is.False);
            Assert.That(Use("SlimePotionPeace", slime));

            var extract = SEntMan.SpawnEntity("SlimeExtractGrey", coords);
            Assert.That(Use("SlimePotionCloning", extract));
            Assert.That(Count("SlimeExtractGrey"), Is.EqualTo(2));
            Assert.That(Use("SlimePotionStrongEnhancer", extract));
            Assert.That(SEntMan.GetComponent<SlimeExtractComponent>(extract).Uses, Is.EqualTo(6));
            Assert.That(Use("SlimePotionCloning", SEntMan.SpawnEntity("SlimeCrossRecurringGrey", coords)), Is.False);

            var clothing = SEntMan.SpawnEntity("ClothingUniformJumpsuitColorGrey", coords);
            Assert.That(Use("SlimePotionPressure", clothing));
            Assert.That(Use("SlimePotionStepproof", clothing));

            var steel = SEntMan.SpawnEntity("SheetSteel10", coords);
            Assert.That(Use("XenoCeruleanCrystal", steel));
            Assert.That(SEntMan.GetComponent<Content.Shared.Stacks.StackComponent>(steel).Count, Is.EqualTo(15));
            Assert.That(Use("XenoCeruleanCrystal", SEntMan.SpawnEntity("SheetPlasma10", coords)), Is.False, "Only simple materials can grow.");

            bool Use(string potion, EntityUid target)
            {
                return _potion.TryApply(SEntMan.SpawnEntity(potion, coords), target, user);
            }
        });
    }

    [Test]
    public async Task CaptureDeviceHoldsACreatureAndPrismaticExtractPaints()
    {
        var coords = await CreateFloor();
        EntityUid user = default, monkey = default, device = default;
        await Server.WaitAssertion(() =>
        {
            user = SEntMan.SpawnEntity(Human, coords);
            monkey = SpawnVictim(Monkey, coords);
            device = SEntMan.SpawnEntity("XenoCaptureDevice", coords);
            Assert.That(_hands.TryPickupAnyHand(user, device));
            SEntMan.GetComponent<SlimeCaptureDeviceComponent>(device).Delay = TimeSpan.FromSeconds(0.1);
            _interaction.InteractDoAfter(user, device, monkey, coords, true);

            var cross = SEntMan.SpawnEntity("SlimeCrossPrismaticRed", coords);
            var steel = SEntMan.SpawnEntity("SheetSteel10", coords);
            _interaction.InteractDoAfter(user, cross, steel, coords, true);
            Assert.That(SEntMan.GetComponent<SlimeTintComponent>(steel).Color, Is.EqualTo(Color.FromHex("#ff3333")));
        });

        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_container.IsEntityInContainer(monkey));
            _interaction.UseInHandInteraction(user, device, false, false);
            Assert.That(_container.IsEntityInContainer(monkey), Is.False);
            _interaction.InteractDoAfter(user, device, monkey, coords, true);
        });

        await Pair.RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_container.IsEntityInContainer(monkey));
            var walk = new ContainerRelayMovementEntityEvent(monkey);
            SEntMan.EventBus.RaiseLocalEvent(device, ref walk);
            Assert.That(_container.IsEntityInContainer(monkey), Is.False, "Whoever takes the creature over has to be able to get out.");
        });
    }
}
