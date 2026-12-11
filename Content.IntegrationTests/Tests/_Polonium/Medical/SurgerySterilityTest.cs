using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Polonium.Medical;

[TestFixture]
[TestOf(typeof(SharedSurgerySystem))]
public sealed class SurgerySterilityTest : GameTest
{
    [TestCase("ClothingHandsGlovesLatex", "ClothingMaskSterile", false, true)]
    [TestCase("ClothingHandsGlovesNitrile", "ClothingMaskSterile", true, false)]
    [TestCase("ClothingHandsGlovesLatex", "Cigarette", false, false)]
    [TestCase("ClothingHandsGlovesColorYellow", "ClothingMaskSterile", false, false)]
    public async Task SurgeonSterility(string gloves, string mask, bool maskDown, bool sterile)
    {
        var map = await Pair.CreateTestMap();
        var surgeon = EntityUid.Invalid;

        await Server.WaitPost(() =>
        {
            surgeon = SEntMan.Spawn("MobHuman", new MapCoordinates(Vector2.Zero, map.MapId));
            var inventory = SEntMan.System<InventorySystem>();
            Assert.That(inventory.SpawnItemInSlot(surgeon, "gloves", gloves, silent: true, force: true));
            Assert.That(inventory.SpawnItemInSlot(surgeon, "mask", mask, silent: true, force: true));
        });
        await Pair.RunTicksSync(5);

        if (maskDown)
        {
            await Server.WaitPost(() =>
            {
                Assert.That(SEntMan.System<InventorySystem>().TryGetSlotEntity(surgeon, "mask", out var worn));
                var action = SEntMan.GetComponent<MaskComponent>(worn!.Value).ToggleActionEntity;
                Assert.That(action, Is.Not.Null, "Sanity check: the sterile mask can be pulled down.");
                SEntMan.System<SharedActionsSystem>().PerformAction(surgeon, (action!.Value, SEntMan.GetComponent<ActionComponent>(action.Value)));
            });
            await Pair.RunSeconds(3);

            await Server.WaitAssertion(() =>
            {
                SEntMan.System<InventorySystem>().TryGetSlotEntity(surgeon, "mask", out var worn);
                Assert.That(SEntMan.GetComponent<MaskComponent>(worn!.Value).IsToggled, "Sanity check: the mask is pulled down.");
            });
        }

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.System<SharedSurgerySystem>().IsSterile(surgeon), Is.EqualTo(sterile),
                $"{gloves} with {mask}{(maskDown ? " pulled down" : "")} should {(sterile ? "" : "not ")}keep surgery sterile."));
    }

    /// <summary>
    /// Abductors operate in combat gloves without a mask; their surgery stays sterile anyway.
    /// </summary>
    [Test]
    public async Task AbductorSurgeryIsSterile()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var abductor = SEntMan.Spawn("MobAbductor", new MapCoordinates(Vector2.Zero, map.MapId));
            var ev = new SurgerySanitizationEvent();
            SEntMan.EventBus.RaiseLocalEvent(abductor, ev);
            Assert.That(ev.Handled, "An abductor's surgery counts as sterile.");
        });
    }
}
