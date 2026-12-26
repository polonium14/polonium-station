using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client._Polonium.WalkAnimation;
using Content.IntegrationTests.Tests.Movement;
using Content.Shared.Inventory;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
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
    public async Task SpriteIsUnchangedAfterWalking()
    {
        await Equip("ClothingUniformJumpsuitClown", "jumpsuit");
        await Equip("ClothingHandsGlovesLatex", "gloves");
        await Equip("ClothingShoesClown", "shoes");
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

    private async Task Equip(EntProtoId id, string slot)
    {
        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.System<InventorySystem>().SpawnItemInSlot(SPlayer, slot, id, force: true)));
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
            foreach (var layer in CEntMan.GetComponent<SpriteComponent>(CPlayer).LayerData)
            {
                layers.Add((layer.Offset, layer.Rotation, layer.ShaderPrototype?.Id, layer.Shader));
            }
        });
        return layers;
    }
}
