using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Xenobiology;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Gravity;
using Content.Server.Polymorph.Systems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Atmos;
using Content.Shared.CCVar;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Xenobiology;

[TestFixture]
[TestOf(typeof(XenoSlimeSystem))]
public sealed partial class XenobiologyTest : GameTest
{
    private const string Slime = "MobXenoSlime";
    private const string Monkey = "MobMonkey";
    private const string Human = "MobHuman";
    private static readonly ProtoId<TechnologyPrototype> Technology = "Xenobiology";

    [SidedDependency(Side.Server)] private readonly SatiationSystem _satiation = default!;
    [SidedDependency(Side.Server)] private readonly XenoSlimeSystem _slimes = default!;
    [SidedDependency(Side.Server)] private readonly XenoSlimeLatchSystem _latch = default!;
    [SidedDependency(Side.Server)] private readonly MobStateSystem _mobState = default!;
    [SidedDependency(Side.Server)] private readonly SharedContainerSystem _container = default!;
    [SidedDependency(Side.Server)] private readonly SharedMapSystem _map = default!;
    [SidedDependency(Side.Server)] private readonly SharedPowerReceiverSystem _power = default!;
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solution = default!;
    [SidedDependency(Side.Server)] private readonly SlimePotionSystem _potion = default!;

    private async Task<EntityCoordinates> CreateFloor(int radius = 3)
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            Lay(map.Grid, radius);

            // Slimes cannot walk without gravity, and the lack of air would keep hurting them.
            SEntMan.System<GravitySystem>().EnableGravity(map.Grid, SEntMan.EnsureComponent<GravityComponent>(map.Grid));
            var air = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
            air.AdjustMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
            air.AdjustMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
            SEntMan.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, air);
        });
        return map.GridCoords;
    }

    private void Lay(Entity<MapGridComponent> grid, int radius)
    {
        var plating = new Tile(Server.ResolveDependency<ITileDefinitionManager>()["Plating"].TileId);
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                _map.SetTile(grid, grid.Comp, new Vector2i(x, y), plating);
            }
        }
    }

    private Entity<XenoSlimeComponent> SpawnSlime(EntityCoordinates coords, bool thinking = false)
    {
        var uid = SEntMan.SpawnEntity(Slime, coords);
        if (!thinking)
            _latch.SetThinking(uid, false);

        // Otherwise it would be up to chance whether a slime splits.
        SetAgeingChance(uid, 0f);
        return (uid, SEntMan.GetComponent<XenoSlimeComponent>(uid));
    }

    /// <summary>
    /// Spawns a creature that does not walk off or push the slime away before it is caught.
    /// </summary>
    private EntityUid SpawnVictim(string prototype, EntityCoordinates slime)
    {
        var uid = SEntMan.SpawnEntity(prototype, slime.Offset(new Vector2(1f, 0f)));
        _latch.SetThinking(uid, false);
        return uid;
    }

    private void Feed(EntityUid slime, float hunger)
    {
        _satiation.SetValue((slime, SEntMan.GetComponent<SatiationComponent>(slime)), SatiationSystem.Hunger, hunger);
    }

    private void Kill(EntityUid uid)
    {
        _mobState.ChangeMobState(uid, MobState.Dead);
    }

    private List<Entity<XenoSlimeComponent>> AllSlimes()
    {
        var list = new List<Entity<XenoSlimeComponent>>();
        var query = SEntMan.EntityQueryEnumerator<XenoSlimeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            list.Add((uid, comp));
        }

        return list;
    }

    private int Count(string prototype)
    {
        var count = 0;
        var query = SEntMan.EntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out _, out var meta))
        {
            if (meta.EntityPrototype?.ID == prototype && meta.EntityLifeStage < EntityLifeStage.Terminating)
                count++;
        }

        return count;
    }

    [Test]
    public async Task FedSlimeGrowsUpAndSplits()
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitPost(() =>
        {
            slime = SpawnSlime(coords);
            Feed(slime, slime.Comp.GrowthHunger + 5f);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Stage, Is.EqualTo(XenoSlimeStage.Adult), "A well fed baby has to grow up.");
            Assert.That(_slimes.GetHunger(slime), Is.LessThan(slime.Comp.GrowthHunger), "Growing up has to cost hunger.");
            Feed(slime, slime.Comp.SplitHunger + 5f);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime), "The parent has to be replaced with its offspring.");
            var offspring = AllSlimes();
            Assert.That(offspring, Has.Count.InRange(2, 4));
            foreach (var child in offspring)
            {
                Assert.That(child.Comp.Stage, Is.EqualTo(XenoSlimeStage.Baby));
            }
        });
    }

    [Test]
    public async Task PopulationLimitStopsSplitting()
    {
        await OverrideCVar(Side.Server, CCVars.XenobiologyMaxSlimes, 2);
        var coords = await CreateFloor();
        await Server.WaitPost(() =>
        {
            for (var i = 0; i < 2; i++)
            {
                var slime = SpawnSlime(coords);
                slime.Comp.Stage = XenoSlimeStage.Adult;
                Feed(slime, slime.Comp.SplitHunger + 20f);
            }
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(AllSlimes(), Has.Count.EqualTo(2), "There is no room for offspring.");
            Kill(AllSlimes()[0]);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
            Assert.That(_slimes.CountPopulation(), Is.EqualTo(2), "A dead slime makes room for exactly one more."));
    }

    [Test]
    public async Task FullMutationChanceBringsARainbowSlime()
    {
        var coords = await CreateFloor();
        await Server.WaitPost(() =>
        {
            var slime = SpawnSlime(coords);
            slime.Comp.Stage = XenoSlimeStage.Adult;
            slime.Comp.MutationChance = 1f;
            Feed(slime, slime.Comp.SplitHunger + 5f);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            var breeds = AllSlimes().Select(slime => slime.Comp.Breed.Id).ToList();
            Assert.That(breeds.Count(breed => breed == "Rainbow"), Is.EqualTo(1));
            Assert.That(breeds, Does.Not.Contain("Grey"), "Every other child has to mutate as well.");

            var rainbow = AllSlimes().Single(slime => slime.Comp.Breed == "Rainbow");
            var name = Server.ResolveDependency<ILocalizationManager>().GetString("slime-breed-rainbow");
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(rainbow).EntityName, Does.Contain(name));
        });
    }

    [Test]
    public async Task HungrySlimeHuntsAMonkeyOnItsOwn()
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        EntityUid monkey = default;
        var before = 0f;
        await Server.WaitPost(() =>
        {
            slime = SpawnSlime(coords, true);
            monkey = SEntMan.SpawnEntity(Monkey, coords.Offset(new Vector2(2f, 0f)));
            Feed(slime, 70f);
            before = _slimes.GetHunger(slime);
        });

        for (var i = 0; i < 20 && slime.Comp.Victim == null; i++)
        {
            await Pair.RunSeconds(1);
        }

        await Server.WaitAssertion(() =>
            Assert.That(slime.Comp.Victim, Is.EqualTo(monkey), "The slime never got hold of the monkey."));
        await Pair.RunSeconds(6);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_slimes.GetHunger(slime), Is.GreaterThan(before));
            Assert.That(SEntMan.System<DamageableSystem>().GetTotalDamage(monkey), Is.GreaterThan(FixedPoint2.Zero));

            SEntMan.DeleteEntity(monkey);
            Assert.That(SEntMan.Deleted(slime), Is.False, "The slime must not disappear along with its victim.");
            Assert.That(slime.Comp.Victim, Is.Null);
        });
    }

    [Test]
    public async Task SplittingWhileFeedingLeavesTheOffspringOnTheFloor()
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        EntityUid monkey = default;
        await Server.WaitAssertion(() =>
        {
            slime = SpawnSlime(coords);
            slime.Comp.Stage = XenoSlimeStage.Adult;
            monkey = SpawnVictim(Monkey, coords);
            Feed(slime, 60f);
            Assert.That(_latch.TryStartLatch(slime, monkey));
        });
        await Pair.RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Victim, Is.EqualTo(monkey));
            Feed(slime, slime.Comp.SplitHunger + 10f);
        });
        await Pair.RunSeconds(4);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime));
            foreach (var child in AllSlimes())
            {
                var parent = SEntMan.GetComponent<TransformComponent>(child).ParentUid;
                Assert.That(parent, Is.EqualTo(child.Comp.Victim ?? coords.EntityId));
            }
        });
    }

    [Test]
    public async Task SlimeStaysWhenItsVictimChangesForm()
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        EntityUid human = default;
        await Server.WaitAssertion(() =>
        {
            slime = SpawnSlime(coords);
            human = SpawnVictim(Human, coords);
            Assert.That(_latch.TryStartLatch(slime, human));
        });
        await Pair.RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Victim, Is.EqualTo(human));
            Assert.That(SEntMan.System<PolymorphSystem>().PolymorphEntity(human, "XenoSlimeAnimal"), Is.Not.Null);
            Assert.That(slime.Comp.Victim, Is.Null);
            Assert.That(SEntMan.GetComponent<TransformComponent>(slime).ParentUid, Is.EqualTo(coords.EntityId));
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(slime).EntityPaused, Is.False);
        });
    }

    [Test]
    public async Task ExtractsDoNotMakeSlimesOverTheLimit()
    {
        await OverrideCVar(Side.Server, CCVars.XenobiologyMaxSlimes, 4);
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            SpawnSlime(coords);
            Assert.That(React(), "Three more slimes still fit.");
            Assert.That(React(), Is.False, "The first extract has already taken the room.");
        });

        bool React()
        {
            var extract = SEntMan.SpawnEntity("SlimeExtractGrey", coords);
            Assert.That(_solution.TryGetSolution(extract, "extract", out var solution));
            _solution.TryAddReagent(solution!.Value, "Plasma", 5);
            return SEntMan.HasComponent<SlimeExtractReactingComponent>(extract);
        }
    }

    [Test]
    public async Task PeopleAreOnlyFoodForHungrySlimesAndFriendsNever()
    {
        var coords = await CreateFloor();
        Entity<XenoSlimeComponent> slime = default;
        EntityUid human = default;
        await Server.WaitPost(() =>
        {
            slime = SpawnSlime(coords, true);
            human = SEntMan.SpawnEntity(Human, coords.Offset(new Vector2(1f, 0f)));
            Feed(slime, slime.Comp.HuntPeopleHunger + 15f);
        });
        await Pair.RunSeconds(6);
        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Victim, Is.Null, "A slime that is not hungry leaves people alone.");
            slime.Comp.Friends.Add(human);
            Feed(slime, 20f);
        });
        await Pair.RunSeconds(6);
        await Server.WaitAssertion(() =>
        {
            Assert.That(slime.Comp.Victim, Is.Null, "A slime does not eat its friends.");
            slime.Comp.Friends.Clear();
        });

        for (var i = 0; i < 20 && slime.Comp.Victim == null; i++)
        {
            await Pair.RunSeconds(1);
        }

        await Server.WaitAssertion(() => Assert.That(slime.Comp.Victim, Is.EqualTo(human)));
    }

    /// <summary>
    /// Runs every reaction of every extract. Errors in the log of the server fail the test as well.
    /// </summary>
    [Test]
    public async Task EveryReactionRunsAndUsesTheExtractUp()
    {
        var map = await Pair.CreateTestMap();
        var extracts = new List<(EntityUid Uid, SlimeReactionPrototype Reaction)>();
        await Server.WaitAssertion(() =>
        {
            foreach (var breed in SProtoMan.EnumeratePrototypes<SlimeBreedPrototype>())
            {
                Assert.That(SProtoMan.Index(breed.Extract)
                    .TryGetComponent<SlimeExtractComponent>(out var template, SEntMan.ComponentFactory));
                Assert.That(template!.Reactions, Is.Not.Empty, $"The extract of {breed.ID} does nothing.");
                foreach (var id in template.Reactions)
                {
                    // Far enough apart for explosions and teleports not to disturb the others.
                    var grid = _map.CreateGridEntity(map.MapId);
                    Lay(grid, 3);
                    SEntMan.System<SharedTransformSystem>().SetWorldPosition(grid, new Vector2(100f * (extracts.Count + 1), 0f));

                    var uid = SEntMan.SpawnEntity(breed.Extract, new EntityCoordinates(grid, new Vector2(0.5f, 0.5f)));
                    var reaction = SProtoMan.Index(id);
                    Assert.That(_solution.TryGetSolution(uid, template.Solution, out var solution));
                    foreach (var (reagent, amount) in reaction.Reagents)
                    {
                        Assert.That(_solution.TryAddReagent(solution!.Value, reagent, amount), $"{id} does not fit in the extract.");
                    }

                    extracts.Add((uid, reaction));
                    Assert.That(SEntMan.HasComponent<SlimeExtractReactingComponent>(uid), $"{id} did not start.");
                }
            }
        });

        await Pair.RunSeconds(8);
        await Server.WaitAssertion(() =>
        {
            foreach (var (uid, reaction) in extracts)
            {
                if (SEntMan.Deleted(uid))
                    continue;

                Assert.That(SEntMan.HasComponent<SlimeExtractReactingComponent>(uid), Is.False, $"{reaction.ID} never ended.");
                Assert.That(SEntMan.GetComponent<SlimeExtractComponent>(uid).Uses, Is.Zero, $"{reaction.ID} was free.");
                Assert.That(_solution.TryGetSolution(uid, "extract", out _, out var left));
                Assert.That(left!.Volume, Is.GreaterThan(FixedPoint2.Zero), $"{reaction.ID} left an empty extract behind.");
            }
        });
    }

    [Test]
    public async Task GrinderTurnsOnlyDeadSlimesIntoExtracts()
    {
        var coords = await CreateFloor();
        EntityUid living = default;
        await Server.WaitPost(() =>
        {
            var grinder = SEntMan.SpawnEntity("SlimeGrinder", coords);
            _power.SetNeedsPower(grinder, false);

            living = SpawnSlime(coords.Offset(new Vector2(-1f, 0f)));
            var dead = SpawnSlime(coords.Offset(new Vector2(1f, 0f)));
            _slimes.SetBreed(dead, "Purple");
            dead.Comp.Extracts = 3;
            Kill(dead);
        });
        await Pair.RunSeconds(8);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(living), Is.False);
            Assert.That(Count("SlimeExtractPurple"), Is.EqualTo(3));
            Assert.That(Count("SlimeExtractGrey"), Is.Zero);
        });
    }

    [Test]
    public async Task RecyclerTakesOnlyDeadMonkeys()
    {
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            var recyclers = SEntMan.System<MonkeyRecyclerSystem>();
            var recycler = SEntMan.SpawnEntity("MonkeyRecycler", coords);
            var comp = SEntMan.GetComponent<MonkeyRecyclerComponent>(recycler);
            var monkey = SEntMan.SpawnEntity(Monkey, coords);
            var human = SEntMan.SpawnEntity(Human, coords);
            Assert.That(recyclers.TryRecycle((recycler, comp), monkey, human, out _), Is.False);

            Kill(monkey);
            Kill(human);
            Assert.That(recyclers.TryRecycle((recycler, comp), human, human, out _), Is.False);
            Assert.That(recyclers.TryRecycle((recycler, comp), monkey, human, out var cube));
            Assert.That(SEntMan.EntityExists(cube));
        });
    }

    [Test]
    public async Task PotionsChangeSlimesAndExtracts()
    {
        var coords = await CreateFloor();
        await Server.WaitAssertion(() =>
        {
            var user = SEntMan.SpawnEntity(Human, coords);
            var slime = SpawnSlime(coords);
            var chance = slime.Comp.MutationChance;

            Assert.That(Use("SlimePotionMutation", slime));
            Assert.That(slime.Comp.MutationChance, Is.GreaterThan(chance));

            for (var i = slime.Comp.Extracts; i < slime.Comp.MaxExtracts; i++)
            {
                Assert.That(Use("SlimePotionSteroid", slime));
            }

            Assert.That(Use("SlimePotionSteroid", slime), Is.False, "Steroids have a limit.");
            Assert.That(slime.Comp.Extracts, Is.EqualTo(slime.Comp.MaxExtracts));

            Assert.That(Use("SlimePotionDocility", slime));
            Assert.That(slime.Comp.Docile);
            Assert.That(Use("SlimePotionSteroid", user), Is.False, "Slime potions do nothing to people.");

            var extract = SEntMan.SpawnEntity("SlimeExtractGrey", coords);
            Assert.That(Use("SlimePotionEnhancer", extract));
            Assert.That(SEntMan.GetComponent<SlimeExtractComponent>(extract).Uses, Is.EqualTo(2));

            var clothing = SEntMan.SpawnEntity("ClothingUniformJumpsuitColorGrey", coords);
            Assert.That(Use("SlimePotionFireproof", clothing));
            Assert.That(Use("SlimePotionFireproof", clothing), Is.False, "The same potion does not work twice.");
            var hardsuit = SEntMan.SpawnEntity("ClothingOuterHardsuitAtmos", coords);
            Assert.That(Use("SlimePotionSpeed", hardsuit));
            Assert.That(Use("SlimePotionFireproof", hardsuit), Is.False, "The potion must not replace better protection.");

            Assert.That(Use("SlimePotionRadio", user));
            Assert.That(Use("SlimePotionRadio", user), Is.False);
            Assert.That(Use("SlimePotionSentience", SEntMan.SpawnEntity(Monkey, coords)));

            bool Use(string potion, EntityUid target)
            {
                return _potion.TryApply(SEntMan.SpawnEntity(potion, coords), target, user);
            }
        });
    }

    [Test]
    public async Task VacuumTakesSlimesInAndLetsThemOut()
    {
        var coords = await CreateFloor();
        EntityUid user = default, tank = default, nozzle = default;
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitAssertion(() =>
        {
            user = SEntMan.SpawnEntity(Human, coords);
            tank = SEntMan.SpawnEntity("ClothingBackpackXenoVac", coords);
            nozzle = SEntMan.SpawnEntity("XenoVacNozzle", coords);
            slime = SpawnSlime(coords.Offset(new Vector2(1f, 0f)));
            slime.Comp.Stage = XenoSlimeStage.Adult;
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(user, nozzle));

            Click(slime);
            Assert.That(_container.IsEntityInContainer(slime), Is.False, "The nozzle does not work without a tank.");
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(user, tank, "back", force: true));
        });
        await Pair.RunSeconds(3);

        await Server.WaitAssertion(() =>
        {
            Click(slime);
            Assert.That(_container.IsEntityInContainer(slime));
            Feed(slime, slime.Comp.SplitHunger + 20f);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(slime), Is.False, "Slimes must not split inside the tank.");
            slime.Comp.HeldHunger = null;
            Feed(slime, 5f);
        });
        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_slimes.GetHunger(slime), Is.GreaterThan(10f), "Slimes must not starve inside the tank.");
            Click(null);
            Assert.That(_container.IsEntityInContainer(slime), Is.False);
        });

        void Click(EntityUid? target)
        {
            var ev = new AfterInteractEvent(user, nozzle, target, coords.Offset(new Vector2(1f, 0f)), true);
            SEntMan.EventBus.RaiseLocalEvent(nozzle, ev);
        }
    }

    [Test]
    public async Task ConsoleNeedsAccessAndMovesSlimesAndMonkeys()
    {
        var coords = await CreateFloor();
        EntityUid user = default, console = default;
        Entity<XenoSlimeComponent> slime = default;
        await Server.WaitPost(() =>
        {
            console = SEntMan.SpawnEntity("ComputerXenobiology", coords);
            _power.SetNeedsPower(console, false);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            user = SEntMan.SpawnEntity(Human, coords.Offset(new Vector2(1f, 0f)));
            Server.PlayerMan.SetAttachedEntity(ServerSession!, user);
            slime = SpawnSlime(coords.Offset(new Vector2(0f, 1f)));

            Activate();
            Assert.That(SEntMan.HasComponent<XenobiologyOperatorComponent>(user), Is.False, "Strangers have no access.");
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(user, SEntMan.SpawnEntity("SciencePDA", coords), "id", force: true));
            Activate();
            Assert.That(SEntMan.HasComponent<XenobiologyOperatorComponent>(user));

            var cube = SEntMan.SpawnEntity("MonkeyCube", coords);
            SEntMan.EventBus.RaiseLocalEvent(console, new InteractUsingEvent(user, cube, console, coords));
            Assert.That(_container.IsEntityInContainer(cube));

            var potion = SEntMan.SpawnEntity("SlimePotionSteroid", coords);
            SEntMan.EventBus.RaiseLocalEvent(console, new InteractUsingEvent(user, potion, console, coords));
            Assert.That(_container.IsEntityInContainer(potion));
        });
        await Pair.RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<XenobiologyOperatorComponent>(user, out var comp), "The user was thrown out of the console.");
            Assert.That(comp!.MonkeyCubes, Is.EqualTo(1));
            SEntMan.System<SharedTransformSystem>().SetCoordinates(comp.Eye, coords.Offset(new Vector2(0f, 1f)));

            Do(new XenobiologyApplyPotionActionEvent());
            Assert.That(slime.Comp.Extracts, Is.EqualTo(2));
            Do(new XenobiologyScanSlimeActionEvent());
            Do(new XenobiologyGrabSlimeActionEvent());
            Assert.That(_container.IsEntityInContainer(slime));
            Do(new XenobiologyReleaseSlimeActionEvent());
            Assert.That(_container.IsEntityInContainer(slime), Is.False);

            SEntMan.System<SharedTransformSystem>().SetCoordinates(comp.Eye, coords.Offset(new Vector2(0f, -2f)));
            Do(new XenobiologyPlaceMonkeyActionEvent());
            Assert.That(Count(Monkey), Is.EqualTo(1));

            Do(new XenobiologyExitActionEvent());
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<XenobiologyOperatorComponent>(user), Is.False);
            Assert.That(SEntMan.GetComponent<XenobiologyConsoleComponent>(console).User, Is.Null);
            Assert.That(Count("XenobiologyConsoleEye"), Is.Zero);

            var cube = SEntMan.SpawnEntity("MonkeyCube", coords);
            SEntMan.EventBus.RaiseLocalEvent(console, new InteractUsingEvent(user, cube, console, coords));
            Assert.That(_container.IsEntityInContainer(cube));
            SEntMan.DeleteEntity(console);
            Assert.That(SEntMan.Deleted(cube), Is.False, "What was in the console has to fall out.");
        });

        void Activate()
        {
            SEntMan.EventBus.RaiseLocalEvent(console, new ActivateInWorldEvent(user, console, true));
        }

        void Do<T>(T ev) where T : Content.Shared.Actions.InstantActionEvent
        {
            ev.Performer = user;
            SEntMan.EventBus.RaiseLocalEvent(console, ev);
            Assert.That(ev.Handled, $"{typeof(T).Name} did nothing.");
        }
    }

    /// <summary>
    /// Without this the whole branch of science would only exist on paper.
    /// </summary>
    [Test]
    public async Task EveryPieceOfEquipmentCanBeObtained()
    {
        await Server.WaitAssertion(() =>
        {
            var unlocked = SProtoMan.Index(Technology).RecipeUnlocks;
            foreach (var packId in new[] { "XenobiologyBoards", "XenobiologyEquipment" })
            {
                foreach (var recipe in SProtoMan.Index<Content.Shared.Lathe.Prototypes.LatheRecipePackPrototype>(packId).Recipes)
                {
                    Assert.That(unlocked, Does.Contain(recipe));
                }

                Assert.That(SProtoMan.EnumeratePrototypes<EntityPrototype>().Any(proto =>
                    proto.TryGetComponent<Content.Shared.Lathe.LatheComponent>(out var lathe, SEntMan.ComponentFactory)
                    && lathe.DynamicPacks.Any(pack => pack.Id == packId)), $"No lathe prints {packId}.");
            }

            // Every breed can be reached from the one that science starts with.
            var known = new HashSet<string> { "Grey", "Rainbow" };
            var queue = new Queue<string>(known);
            while (queue.TryDequeue(out var id))
            {
                var breed = SProtoMan.Index<SlimeBreedPrototype>(id);
                foreach (var mutation in breed.Mutations)
                {
                    if (known.Add(mutation))
                        queue.Enqueue(mutation);
                }

                if (breed.Special is { } special && known.Add(special.Breed))
                    queue.Enqueue(special.Breed);
            }

            Assert.That(known, Is.EquivalentTo(SProtoMan.EnumeratePrototypes<SlimeBreedPrototype>().Select(breed => breed.ID)));
        });
    }
}
