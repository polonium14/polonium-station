using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Polonium.Kitchen;
using Content.Shared.Kitchen.EntitySystems;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Kitchen;

[TestFixture]
[TestOf(typeof(CountsAsIngredientComponent))]
public sealed class CountsAsIngredientTest : GameTest
{
    /// <summary>
    /// Microwave recipes take every copy of a dish, such as miso soup from a paid vending machine, as the original.
    /// </summary>
    [Test]
    public async Task CopyCooksLikeOriginal()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var compFact = server.ResolveDependency<IComponentFactory>();

        await server.WaitAssertion(() =>
        {
            var microwave = entMan.System<MicrowaveSystem>();

            Assert.Multiple(() =>
            {
                foreach (var proto in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
                {
                    if (proto.Abstract || !proto.TryComp<CountsAsIngredientComponent>(out var countsAs, compFact))
                        continue;

                    var copy = entMan.SpawnEntity(proto.ID, MapCoordinates.Nullspace);
                    var solids = microwave.GetTotalIngredients(new List<EntityUid> { copy }).Solids;
                    Assert.That(solids.ContainsKey(countsAs.Ingredient), $"{proto.ID} doesn't cook as {countsAs.Ingredient}.");
                    Assert.That(solids.ContainsKey(proto.ID), Is.False, $"{proto.ID} still cooks as itself.");
                    entMan.DeleteEntity(copy);
                }
            });
        });
    }
}
