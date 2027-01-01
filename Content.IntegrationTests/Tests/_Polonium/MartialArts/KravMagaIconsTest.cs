#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Polonium.MartialArts;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.MartialArts;

/// <summary>
/// Every readied move has an icon on the action bar.
/// </summary>
[TestOf(typeof(KravMagaActionComponent))]
public sealed class KravMagaIconsTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, PreloadClientResources = true };

    [Test]
    public async Task ActionsHaveIconsTest()
    {
        await Client.WaitAssertion(() =>
        {
            var protoMan = Client.ResolveDependency<IPrototypeManager>();
            var factory = Client.ResolveDependency<IComponentFactory>();
            var actions = protoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(proto => proto.HasComp<KravMagaActionComponent>(factory))
                .ToList();

            Assert.That(actions, Is.Not.Empty);
            using (Assert.EnterMultipleScope())
            {
                foreach (var action in actions)
                {
                    Assert.That(action.TryComp<SpriteComponent>(out var sprite, factory), action.ID);
                    Assert.That(sprite?.AllLayers.Any(layer => layer.RsiState.IsValid), Is.True, action.ID);
                }
            }
        });
    }
}
