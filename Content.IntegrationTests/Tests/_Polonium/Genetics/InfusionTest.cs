#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Genetics.Infusion;
using Content.Shared._Polonium.Genetics.Infusion;
using Content.Shared.Administration.Systems;
using Content.Shared.Body;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;

namespace Content.IntegrationTests.Tests._Polonium.Genetics;

[TestOf(typeof(DnaInfuserSystem))]
public sealed class InfusionTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    private InfusedOrganSystem Infused => SEntMan.System<InfusedOrganSystem>();

    private string[] GetComponents(EntityUid mob)
    {
        return SEntMan.GetComponents(mob)
            .Select(comp => SEntMan.ComponentFactory.GetComponentName(comp.GetType()))
            .Where(name => name is not ("StatusEffectContainer" or "SpO2Reading")) // everybody gets these at some point
            .Order()
            .ToArray();
    }

    /// <summary>
    /// Every set can be completed by a human and removing the organs takes everything back.
    /// </summary>
    [Test]
    public async Task InfusionsLeaveNoTrace()
    {
        var map = await Pair.CreateTestMap();
        var mobs = new Dictionary<InfusionPrototype, (EntityUid Mob, string[] Components)>();
        await Server.WaitPost(() =>
        {
            foreach (var infusion in SProtoMan.EnumeratePrototypes<InfusionPrototype>())
            {
                mobs[infusion] = (SSpawnAtPosition("MobHuman", map.GridCoords), []);
            }
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var (infusion, (mob, _)) in mobs.ToArray())
                {
                    mobs[infusion] = (mob, GetComponents(mob));
                    var id = infusion.ID;
                    Assert.That(Server.ResolveDependency<ILocalizationManager>().HasString(infusion.Name), Is.True, $"{id} has no name");
                    var body = SComp<BodyComponent>(mob);
                    var count = body.Organs!.Count;
                    foreach (var _ in infusion.Organs)
                    {
                        Assert.That(Infused.TryInfuse(mob, id), Is.Not.Null, $"{id} could not replace an organ");
                    }

                    Assert.That(body.Organs.Count, Is.EqualTo(count), $"{id} changed the number of organs");
                    Assert.That(Infused.TryInfuse(mob, id), Is.Null, $"{id} replaced the same organ again");
                    Assert.That(Infused.HasBonus(mob, id), Is.EqualTo(infusion.BonusOrgans > 0), $"{id} has a wrong bonus");
                }
            });
        });
        await RunTicksSync(15);

        await Server.WaitPost(() =>
        {
            var containers = SEntMan.System<SharedContainerSystem>();
            var rejuvenate = SEntMan.System<RejuvenateSystem>();
            foreach (var (mob, _) in mobs.Values)
            {
                var organs = SComp<BodyComponent>(mob).Organs!;
                foreach (var organ in organs.ContainedEntities.ToArray())
                {
                    if (SEntMan.HasComponent<InfusedOrganComponent>(organ))
                        containers.Remove(organ, organs, force: true);
                }

                // gives the normal organs back, a body without a heart changes on its own
                rejuvenate.PerformRejuvenate(mob);
            }
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var (infusion, (mob, before)) in mobs)
                {
                    var after = GetComponents(mob);
                    Assert.That(after.Except(before), Is.Empty, $"{infusion.ID} left components behind");
                    Assert.That(before.Except(after), Is.Empty, $"{infusion.ID} removed components for good");
                    var effects = SComp<StatusEffectContainerComponent>(mob).ActiveStatusEffects?.ContainedEntities ?? [];
                    Assert.That(effects.Select(uid => SComp<MetaDataComponent>(uid).EntityPrototype!.ID).Where(name => name.StartsWith("StatusEffectInfusion")),
                        Is.Empty, $"{infusion.ID} left status effects behind");
                    SEntMan.DeleteEntity(mob);
                }
            });
        });
    }

    /// <summary>
    /// The machine uses up a dead animal and gives an organ of its kind to the person inside.
    /// </summary>
    [Test]
    [TestCase("MobCarp", "Carp")]
    [TestCase("MobSloth", "Fly")] // too strange for a new infuser
    [TestCase("MobGoat", "Fly")]
    public async Task InfuserWorks(string animal, string expected)
    {
        var map = await Pair.CreateTestMap();
        EntityUid infuser = default, mob = default, source = default;
        var containers = SEntMan.System<SharedContainerSystem>();
        await Server.WaitAssertion(() =>
        {
            infuser = SSpawnAtPosition("DnaInfuser", map.GridCoords);
            SComp<Content.Server.Power.Components.ApcPowerReceiverComponent>(infuser).NeedsPower = false;
            mob = SSpawnAtPosition("MobHuman", map.GridCoords);
            source = SSpawnAtPosition(animal, map.GridCoords);
            SEntMan.System<MobStateSystem>().ChangeMobState(source, MobState.Dead);
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            foreach (var target in new[] { mob, source })
            {
                var ev = new Content.Shared.DragDrop.DragDropTargetEvent(mob, target);
                SEntMan.EventBus.RaiseLocalEvent(infuser, ref ev);
                Assert.That(ev.Handled, Is.True, $"{SEntMan.ToPrettyString(target)} was not inserted");
            }

            var activate = new ActivateInWorldEvent(mob, infuser, true);
            SEntMan.EventBus.RaiseLocalEvent(infuser, activate);
            Assert.That(SComp<DnaInfuserComponent>(infuser).EndTime, Is.Not.Null, "it did not start");
        });
        await RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(source), Is.True, "the animal was not used up");
            Assert.That(containers.IsEntityInContainer(mob), Is.False, "the person is still inside");
            var organs = SComp<BodyComponent>(mob).Organs!.ContainedEntities
                .Where(uid => SEntMan.HasComponent<InfusedOrganComponent>(uid))
                .ToList();
            Assert.That(organs, Has.Count.EqualTo(1));
            Assert.That(SComp<InfusedOrganComponent>(organs[0]).Infusion.Id, Is.EqualTo(expected));
        });
    }
}
