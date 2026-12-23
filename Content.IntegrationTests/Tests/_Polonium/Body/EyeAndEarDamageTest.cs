using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Body;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.StatusEffectNew;
using Content.Shared.Tools.Components;
using Content.Shared.Trigger.Systems;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Polonium.Body;

/// <summary>
/// Welding without a mask burns the eye organ, damaged eyes blur sight from their first damage,
/// and a flashbang hurts eyes and ears and deafens everyone without ear protection.
/// </summary>
[TestFixture]
public sealed class EyeAndEarDamageTest : GameTest
{
    private OrganIntegrityComponent Organ(EntityUid body, string category)
    {
        var organ = SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities
            .Single(o => SEntMan.GetComponent<OrganComponent>(o).Category == category);
        return SEntMan.GetComponent<OrganIntegrityComponent>(organ);
    }

    [Test]
    public async Task WeldingWithoutAMaskBurnsTheEyes()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;
        var welder = EntityUid.Invalid;

        await Server.WaitPost(() =>
        {
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            welder = SEntMan.SpawnAtPosition("Welder", map.GridCoords);
            Assert.That(SEntMan.System<ItemToggleSystem>().TryActivate(welder, body), Is.True);
            SEntMan.EventBus.RaiseLocalEvent(welder, new ToolUseAttemptEvent(body, 0f));
        });
        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var eyes = Organ(body, "Eyes");
            var lost = 1f - eyes.OrganIntegrity.Float() / eyes.IntegrityCap.Float();
            var blindable = SEntMan.GetComponent<BlindableComponent>(body);
            Assert.Multiple(() =>
            {
                Assert.That(lost, Is.InRange(0.09f, 0.26f), "One weld takes 10-25% of the eyes.");
                Assert.That(blindable.MinDamage, Is.EqualTo((int) MathF.Round(lost * (blindable.MaxDamage - 1))),
                    "Sight blurs in step with the eyes' damage.");
                Assert.That(blindable.MinDamage, Is.GreaterThan(0));
            });
        });
    }

    [Test]
    public async Task FlashbangHurtsUnprotectedEyesAndEars()
    {
        var map = await Pair.CreateTestMap();
        var exposed = EntityUid.Invalid;
        var protectedBody = EntityUid.Invalid;
        var grenade = EntityUid.Invalid;

        await Server.WaitPost(() =>
        {
            grenade = SEntMan.SpawnAtPosition("GrenadeFlashBang", map.GridCoords);
            exposed = SEntMan.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid, new Vector2(1, 0)));
            protectedBody = SEntMan.SpawnAtPosition("MobHuman", new EntityCoordinates(map.Grid, new Vector2(-1, 0)));
            var headset = SEntMan.SpawnAtPosition("ClothingHeadsetAltSecurity", map.GridCoords);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(protectedBody, headset, "ears", force: true), Is.True);
            SEntMan.System<TriggerSystem>().Trigger(grenade, key: "timer");
        });
        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var status = SEntMan.System<StatusEffectsSystem>();
            Assert.Multiple(() =>
            {
                Assert.That(Organ(exposed, "Ears").OrganIntegrity, Is.LessThan(Organ(exposed, "Ears").IntegrityCap));
                Assert.That(status.HasEffectComp<DeafenedStatusEffectComponent>(exposed), Is.True, "The bang deafens.");
                Assert.That(Organ(exposed, "Eyes").OrganIntegrity, Is.LessThan(Organ(exposed, "Eyes").IntegrityCap),
                    "The flash burns eyes it reaches.");

                Assert.That(Organ(protectedBody, "Ears").OrganIntegrity, Is.EqualTo(Organ(protectedBody, "Ears").IntegrityCap),
                    "An over-ear headset keeps the bang out.");
                Assert.That(status.HasEffectComp<DeafenedStatusEffectComponent>(protectedBody), Is.False);
            });
        });
    }
}
