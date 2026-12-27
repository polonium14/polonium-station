#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Genetics;
using Content.Server.Body.Components;
using Content.Server.Cloning;
using Content.Server.Polymorph.Components;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Actions.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Temperature.Components;
using Content.Shared.Traits.Assorted;
using Content.Shared.Weapons.Melee;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Genetics;

[TestOf(typeof(MutationSystem))]
public sealed class MutationTest : GameTest
{
    private const int Batch = 24;

    private static readonly EntProtoId<MutationComponent> Blindness = "MutationBlindness";
    private static readonly EntProtoId<MutationComponent> ColdAdaptation = "MutationColdAdaptation";
    private static readonly EntProtoId<MutationComponent> ElasticArms = "MutationElasticArms";
    private static readonly EntProtoId<MutationComponent> Hulk = "MutationHulk";
    private static readonly EntProtoId<MutationComponent> MendingTouch = "MutationMendingTouch";
    private static readonly EntProtoId<MutationComponent> Mimicry = "MutationMimicry";
    private static readonly EntProtoId<MutationComponent> Monkified = "MutationMonkified";
    private static readonly EntProtoId<MutationComponent> NearSightedness = "MutationNearSightedness";
    private static readonly EntProtoId<MutationComponent> Ork = "MutationOrk";
    private static readonly EntProtoId<MutationComponent> Telekinesis = "MutationTelekinesis";
    private static readonly EntProtoId<MutationComponent> ThermalVision = "MutationThermalVision";
    private static readonly EntProtoId<MutationComponent> XRay = "MutationXRay";

    // these are created on demand and don't do anything by themselves
    private static readonly HashSet<string> Leftovers =
    [
        "StatusEffectContainer",
        "Actions",
        "ContainerManager",
        "ScaleVisuals",
        "ContentEye",
        "SpO2Reading", // everybody gets it with the first medical update
    ];

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    private MutationSystem Mutations => SEntMan.System<MutationSystem>();

    private sealed record Snapshot(HashSet<string> Components, List<string> Effects, int Actions, float[] Values);

    private Snapshot Take(EntityUid mob)
    {
        var components = SEntMan.GetComponents(mob)
            .Where(comp => comp.LifeStage <= ComponentLifeStage.Running)
            .Select(comp => SEntMan.ComponentFactory.GetComponentName(comp.GetType()))
            .Where(name => !Leftovers.Contains(name))
            .ToHashSet();

        var effects = new List<string>();
        if (STryComp<StatusEffectContainerComponent>(mob, out var container) && container.ActiveStatusEffects is { } active)
            effects.AddRange(active.ContainedEntities.Select(uid => SComp<MetaDataComponent>(uid).EntityPrototype!.ID).Order());

        var temperature = SComp<TemperatureDamageComponent>(mob);
        var regulator = SComp<ThermalRegulatorComponent>(mob);
        var melee = SComp<MeleeWeaponComponent>(mob);
        var eye = SComp<ContentEyeComponent>(mob);
        float[] values =
        [
            temperature.ColdDamageThreshold,
            temperature.HeatDamageThreshold,
            regulator.ShiveringHeatRegulation,
            regulator.SweatHeatRegulation,
            regulator.MetabolismHeat,
            regulator.ImplicitHeatRegulation,
            melee.Range,
            eye.MaxZoom.X,
            Mutations.GetInstability(mob),
        ];

        return new(components, effects, SComp<ActionsComponent>(mob).Actions.Count, values);
    }

    [Test]
    public async Task MutationsLeaveNoTrace()
    {
        var map = await Pair.CreateTestMap();
        List<EntProtoId<MutationComponent>> ids = [];
        await Server.WaitPost(() => ids = Mutations.AllMutations.Keys.OrderBy(id => id.Id).ToList());
        Assert.That(ids, Is.Not.Empty);

        foreach (var batch in ids.Chunk(Batch))
        {
            var mobs = new Dictionary<EntProtoId<MutationComponent>, EntityUid>();
            var before = new Dictionary<EntProtoId<MutationComponent>, Snapshot>();
            var added = new Dictionary<EntProtoId<MutationComponent>, EntityUid>();

            await Server.WaitPost(() =>
            {
                foreach (var id in batch)
                {
                    mobs[id] = SSpawnAtPosition("MobHuman", map.GridCoords);
                    // otherwise it would be lost together with the instability of a foreign one
                    SComp<MutatableComponent>(mobs[id]).Dormant.Remove(id);
                }
            });
            await RunTicksSync(5);

            await Server.WaitAssertion(() =>
            {
                Assert.Multiple(() =>
                {
                    foreach (var id in batch)
                    {
                        before[id] = Take(mobs[id]);
                        Assert.That(Mutations.AddMutation(mobs[id], id), Is.True, $"{id} was not added");
                    }

                    foreach (var id in batch)
                    {
                        var mob = SEntMan.EntityQuery<MutationComponent, MetaDataComponent, TransformComponent>()
                            .Single(ent => ent.Item2.EntityPrototype?.ID == id.Id && ent.Item1.Target != null && ent.Item3.MapUid == map.MapUid)
                            .Item1.Target!.Value;
                        added[id] = mob;
                        Assert.That(Mutations.HasMutation(mob, id), Is.True, $"{id} is missing after being added");
                    }
                });
            });
            await RunTicksSync(15);

            await Server.WaitAssertion(() =>
            {
                Assert.Multiple(() =>
                {
                    foreach (var id in batch)
                    {
                        Assert.That(Mutations.RemoveMutation(added[id], id), Is.True, $"{id} was not removed");
                    }
                });
            });
            await RunTicksSync(5);

            await Server.WaitAssertion(() =>
            {
                Assert.Multiple(() =>
                {
                    foreach (var id in batch)
                    {
                        var after = Take(mobs[id]);
                        Assert.That(SEntMan.IsPaused(mobs[id]), Is.False, $"{id} did not give the original body back");
                        Assert.That(after.Components.Except(before[id].Components), Is.Empty, $"{id} left components behind");
                        Assert.That(before[id].Components.Except(after.Components), Is.Empty, $"{id} removed components for good");
                        Assert.That(after.Effects, Is.EqualTo(before[id].Effects), $"{id} left status effects behind");
                        Assert.That(after.Actions, Is.EqualTo(before[id].Actions), $"{id} left actions behind");
                        Assert.That(after.Values, Is.EqualTo(before[id].Values).Within(0.1f).Percent, $"{id} left changed values behind");
                    }

                    foreach (var mob in mobs.Values)
                    {
                        SEntMan.DeleteEntity(mob);
                    }
                });
            });
            await RunTicksSync(5);
        }
    }

    [Test]
    public async Task EveryMutationHasText()
    {
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var id in Mutations.AllMutations.Keys)
                {
                    Assert.That(Server.ResolveDependency<ILocalizationManager>().HasString(id + "-mutated"), Is.True, $"{id} has no text for getting it");
                }
            });
        });
    }

    [Test]
    public async Task RecipesWork()
    {
        await Server.WaitAssertion(() =>
        {
            var recipes = SProtoMan.EnumeratePrototypes<MutationRecipePrototype>().ToList();
            Assert.That(recipes, Is.Not.Empty);
            Assert.Multiple(() =>
            {
                foreach (var recipe in recipes)
                {
                    Assert.That(recipe.Required, Has.Count.EqualTo(2), $"{recipe.ID} can't be used by the console");
                    var ingredients = recipe.Required.ToList();
                    Assert.That(Mutations.CombineMutations(ingredients[0], ingredients[1]), Is.EqualTo(recipe.Result), recipe.ID);
                    Assert.That(Mutations.CombineMutations(ingredients[1], ingredients[0]), Is.EqualTo(recipe.Result), recipe.ID);

                    // there has to be a way to get both ingredients without admins
                    foreach (var ingredient in ingredients)
                    {
                        Assert.That(Mutations.UnlockedMutations.Contains(ingredient) || Mutations.HasRecipe(ingredient), Is.True,
                            $"{recipe.ID} needs {ingredient}, which can't be found by a player");
                    }
                }
            });
        });
    }

    [Test]
    public async Task InstabilityMeltsDna()
    {
        var map = await Pair.CreateTestMap();
        var mob = EntityUid.Invalid;
        var effects = SEntMan.System<StatusEffectsSystem>();
        await Server.WaitAssertion(() =>
        {
            mob = SSpawnAtPosition("MobHuman", map.GridCoords);
            var comp = SComp<MutatableComponent>(mob);
            comp.Dormant.Clear();
            comp.Dormant.Add(Telekinesis);

            Assert.That(Mutations.AddMutation(mob, Telekinesis), Is.True);
            Assert.That(Mutations.GetInstability(mob), Is.Zero, "a mutation from its own DNA must be free");

            Mutations.AddMutation(mob, ThermalVision);
            Mutations.AddMutation(mob, MendingTouch);
            Assert.That(effects.HasStatusEffect(mob, comp.MeltingEffect), Is.False);
            Mutations.AddMutation(mob, ElasticArms);
            Assert.That(effects.HasStatusEffect(mob, comp.MeltingEffect), Is.True);

            // a cleanser stops it
            Mutations.RemoveMutation(mob, ElasticArms);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            var comp = SComp<MutatableComponent>(mob);
            Assert.That(effects.HasStatusEffect(mob, comp.MeltingEffect), Is.False);
            Assert.That(Mutations.HasMutation(mob, ThermalVision), Is.True, "stopping the melting must not have any effects");

            comp.MeltDuration = TimeSpan.FromSeconds(1);
            Mutations.AddMutation(mob, ElasticArms);
        });
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            // it can be gibbed, turned into an animal or hurt
            if (!STryComp<MutatableComponent>(mob, out var comp))
                return;

            Assert.That(comp.Mutations, Is.Empty);
            Assert.That(Mutations.GetInstability(mob), Is.Zero);
            Assert.That(SEntMan.IsPaused(mob)
                || SComp<MetaDataComponent>(mob).EntityLifeStage >= EntityLifeStage.Terminating
                || SEntMan.System<MobStateSystem>().IsIncapacitated(mob)
                || SComp<DamageableComponent>(mob).TotalDamage > 0, Is.True, "nothing happened");
        });
    }

    [Test]
    public async Task MonkeysCanBeHumanized()
    {
        var map = await Pair.CreateTestMap();
        var monkey = EntityUid.Invalid;
        await Server.WaitPost(() => monkey = SSpawnAtPosition("MobMonkey", map.GridCoords));
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Mutations.HasMutation(monkey, Monkified), Is.True);
            Assert.That(Mutations.RemoveMutation(monkey, Monkified), Is.True);
            var body = SEntMan.EntityQuery<PolymorphedEntityComponent, MetaDataComponent>()
                .Single(ent => ent.Item1.Parent == monkey);
            Assert.That(body.Item2.EntityPrototype?.ID, Is.EqualTo("MobHuman"));
        });
    }

    /// <summary>
    /// Losing a mutation while its power is active must not leave the user changed.
    /// </summary>
    [Test]
    public async Task ActivePowersEndWithTheMutation()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var user = SSpawnAtPosition("MobHuman", map.GridCoords);
            var target = SSpawnAtPosition("MobHuman", map.GridCoords);
            var enzymes = SEntMan.System<UniqueEnzymesSystem>();
            var original = SComp<MetaDataComponent>(user).EntityName;
            SEntMan.System<MetaDataSystem>().SetEntityName(target, "Somebody Else");

            Assert.That(Mutations.AddMutation(user, XRay), Is.True);
            var instant = new MutationInstantActionEvent { Performer = user };
            SEntMan.EventBus.RaiseLocalEvent(GetMutation(user, XRay), instant);
            Assert.That(SComp<EyeComponent>(user).DrawFov, Is.False, "x-ray does nothing");
            Mutations.RemoveMutation(user, XRay);
            Assert.That(SComp<EyeComponent>(user).DrawFov, Is.True, "x-ray stays forever");

            Assert.That(Mutations.AddMutation(user, Mimicry), Is.True);
            var copy = new MutationEntityActionEvent { Performer = user, Target = target };
            SEntMan.EventBus.RaiseLocalEvent(GetMutation(user, Mimicry), copy);
            Assert.That(SComp<MetaDataComponent>(user).EntityName, Is.EqualTo("Somebody Else"));
            Mutations.RemoveMutation(user, Mimicry);
            Assert.That(SComp<MetaDataComponent>(user).EntityName, Is.EqualTo(original), "the copied look stays forever");
            Assert.That(enzymes.GetEnzymes(user).Name, Is.EqualTo(original));
        });
    }

    /// <summary>
    /// A clone doesn't get active mutations, so it can't get their effects either.
    /// </summary>
    [Test]
    public async Task ClonesAreClean()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var cloning = SEntMan.System<CloningSystem>();
            var user = SSpawnAtPosition("MobHuman", map.GridCoords);
            var target = SSpawnAtPosition("MobHuman", map.GridCoords);
            SEntMan.System<MetaDataSystem>().SetEntityName(target, "Somebody Else");
            var original = SComp<MetaDataComponent>(user).EntityName;
            var before = Take(user);

            Assert.That(Mutations.AddMutation(user, ElasticArms), Is.True);
            Assert.That(Mutations.AddMutation(user, ColdAdaptation), Is.True);
            Assert.That(Mutations.AddMutation(user, Mimicry), Is.True);
            var copy = new MutationEntityActionEvent { Performer = user, Target = target };
            SEntMan.EventBus.RaiseLocalEvent(GetMutation(user, Mimicry), copy);
            Assert.That(SComp<MetaDataComponent>(user).EntityName, Is.EqualTo("Somebody Else"));

            Assert.That(cloning.TryCloning(user, null, "CloningPod", out var clone), Is.True);
            Assert.That(SComp<MutatableComponent>(clone!.Value).Mutations, Is.Empty);
            Assert.That(Take(clone.Value).Values, Is.EqualTo(before.Values).Within(0.1f).Percent, "the clone kept values changed by mutations");
            Assert.That(SComp<MetaDataComponent>(clone.Value).EntityName, Is.EqualTo(original), "the clone kept the copied name");
        });
    }

    /// <summary>
    /// The new mutation shares effects with the one it replaces and must not lose them.
    /// </summary>
    [Test]
    public async Task ReplacingMutationsWorks()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var mob = SSpawnAtPosition("MobHuman", map.GridCoords);
            var enzymes = SEntMan.System<UniqueEnzymesSystem>();
            var skin = enzymes.GetEnzymes(mob).SkinColor;
            Assert.That(Mutations.AddMutation(mob, Hulk), Is.True);
            Assert.That(enzymes.GetEnzymes(mob).SkinColor, Is.Not.EqualTo(skin));
            Assert.That(Mutations.AddMutation(mob, Ork), Is.True);
            Assert.That(Mutations.HasMutation(mob, Hulk), Is.False);
            Assert.That(SEntMan.System<StatusEffectsSystem>().HasStatusEffect(mob, "StatusEffectMutationHulk"), Is.True);
            Assert.That(Mutations.RemoveMutation(mob, Ork), Is.True);
            Assert.That(enzymes.GetEnzymes(mob).SkinColor, Is.EqualTo(skin), "the skin stays green");

            Assert.That(Mutations.AddMutation(mob, NearSightedness), Is.True);
            Assert.That(Mutations.AddMutation(mob, Blindness), Is.True);
            Assert.That(SEntMan.HasComponent<PermanentBlindnessComponent>(mob), Is.True, "the mob can see");
        });
    }

    private EntityUid GetMutation(EntityUid mob, EntProtoId<MutationComponent> id)
    {
        return SComp<MutatableComponent>(mob).Mutations[id];
    }
}
