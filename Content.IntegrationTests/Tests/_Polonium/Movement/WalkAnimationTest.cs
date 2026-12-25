using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Polonium.WalkAnimation;
using Content.IntegrationTests.Tests.Movement;
using Content.Shared._Polonium.WalkAnimation;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Movement;

[TestOf(typeof(WalkAnimationSystem))]
public sealed class WalkAnimationTest : MovementTest
{
    private const float FrameTime = 1f / 60f;

    /// <summary>
    /// The animation borrows the sprite layers of a mob and must give every one of them back unchanged.
    /// </summary>
    [Test]
    [TestCase(false)]
    [TestCase(true)]
    public async Task SpriteIsUnchangedAfterWalking(bool hop)
    {
        await Equip("ClothingUniformJumpsuitClown", "jumpsuit");
        await Equip("ClothingHandsGlovesLatex", "gloves");
        var shoes = await Equip("ClothingShoesClown", "shoes");
        if (hop)
            await Server.WaitAssertion(() => Assert.That(SEntMan.System<ItemToggleSystem>().TryActivate(shoes, SPlayer)));

        await RunTicks(10);
        var before = await GetLayers();

        await SetMovementKey(DirectionFlag.East, BoundKeyState.Down);
        var changed = false;
        for (var i = 0; i < 25; i++)
        {
            await RunFrame();
            changed |= !before.SequenceEqual(await GetLayers());
        }

        await SetMovementKey(DirectionFlag.East, BoundKeyState.Up);
        for (var i = 0; i < 90; i++)
        {
            await RunFrame();
        }

        Assert.That(changed, "The walking mob is not animated.");
        Assert.That(await GetLayers(), Is.EqualTo(before));
    }

    [Test]
    public async Task ClownShoesHopOnlyWhileWorn()
    {
        var shoes = await Equip("ClothingShoesClown", "shoes");
        AssertComp<HopGaitComponent>(false, Player);

        await Server.WaitAssertion(() => Assert.That(SEntMan.System<ItemToggleSystem>().TryActivate(shoes, SPlayer)));
        await RunTicks(5);
        AssertComp<HopGaitComponent>(true, Player);
        Assert.That(CEntMan.HasComponent<HopGaitComponent>(CPlayer));

        await Server.WaitAssertion(() => Assert.That(SEntMan.System<InventorySystem>().TryUnequip(SPlayer, "shoes", force: true)));
        await RunTicks(5);
        AssertComp<HopGaitComponent>(false, Player);
        Assert.That(CEntMan.HasComponent<HopGaitComponent>(CPlayer), Is.False);
    }

    private async Task<EntityUid> Equip(EntProtoId id, string slot)
    {
        var item = EntityUid.Invalid;
        await Server.WaitAssertion(() =>
        {
            item = SEntMan.SpawnAtPosition(id, SEntMan.GetCoordinates(PlayerCoords));
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(SPlayer, item, slot, force: true));
        });
        return item;
    }

    // Integration tests run no frames, only ticks.
    private async Task RunFrame()
    {
        await RunTicks(1);
        await Client.WaitPost(() => CEntMan.System<WalkAnimationSystem>().FrameUpdate(FrameTime));
    }

    private async Task<List<(Vector2 Offset, Angle Rotation, string Prototype, ShaderInstance Shader)>> GetLayers()
    {
        var layers = new List<(Vector2, Angle, string, ShaderInstance)>();
        await Client.WaitPost(() =>
        {
            foreach (var layer in CEntMan.GetComponent<SpriteComponent>(CPlayer).AllLayers.Cast<SpriteComponent.Layer>())
            {
                layers.Add((layer.Offset, layer.Rotation, layer.ShaderPrototype?.Id, layer.Shader));
            }
        });
        return layers;
    }
}
