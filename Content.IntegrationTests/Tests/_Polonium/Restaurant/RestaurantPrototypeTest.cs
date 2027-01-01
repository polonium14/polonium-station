using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Polonium.Economy;
using Content.Shared._Polonium.Restaurant;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Kitchen;
using Content.Shared.Nutrition.Components;
using Content.Shared.Stacks;
using Content.Shared.Tools.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Restaurant;

/// <summary>
/// Checks the menus of robot tourists.
/// </summary>
[TestFixture]
[TestOf(typeof(RestaurantOrderPrototype))]
public sealed class RestaurantPrototypeTest : GameTest
{
    /// <summary>
    /// Drinks that come ready from a bottle or a dispenser, without a reaction.
    /// </summary>
    private static readonly HashSet<string> PouredDrinks =
    [
        "Beer", "Ale", "Whiskey", "Tequila", "Gin", "Sake", "Cognac", "Rum", "Coffee", "GreenTea", "Champagne", "BetweenTheSheets", "BrancaMenta",
    ];

    /// <summary>
    /// Every order is one clear thing, and every guest and venue has something to order.
    /// </summary>
    [Test]
    public async Task OrdersAndGuestsAreComplete()
    {
        var server = Pair.Server;
        var proto = server.ProtoMan;

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var order in proto.EnumeratePrototypes<RestaurantOrderPrototype>())
                {
                    var kinds = (order.Item != null ? 1 : 0) + (order.Reagent != null ? 1 : 0) + (order.OpenerSlots != null ? 1 : 0);
                    Assert.That(kinds, Is.EqualTo(1), $"{order.ID} must be an item, a drink or the opener's clothing.");
                    Assert.That(order.Price, Is.Positive, $"{order.ID} has no price.");

                    // A guest eats the whole entity, so a stack would be a loss for whoever serves it.
                    if (order.Item is { } item)
                        Assert.That(proto.Index(item).HasComp<StackComponent>(server.EntMan.ComponentFactory), Is.False, $"{item} is a stack.");
                }

                foreach (var venue in proto.EnumeratePrototypes<RestaurantVenuePrototype>())
                {
                    foreach (var customer in venue.Customers.Keys)
                    {
                        Assert.That(proto.Index(customer).Orders.GetValueOrDefault(venue.ID), Is.Not.Null.And.Not.Empty,
                            $"{customer} comes to {venue.ID} but orders nothing there.");
                    }
                }
            });
        });
    }

    /// <summary>
    /// The kitchen and the bar can make everything the guests order.
    /// </summary>
    [Test]
    public async Task OrdersCanBeMade()
    {
        var server = Pair.Server;
        var proto = server.ProtoMan;
        var factory = server.EntMan.ComponentFactory;

        await server.WaitAssertion(() =>
        {
            var cooked = proto.EnumeratePrototypes<MicrowaveMealRecipePrototype>().Select(recipe => recipe.Result.ToString()).ToHashSet();
            var mixed = proto.EnumeratePrototypes<ReactionPrototype>().SelectMany(reaction => reaction.Products.Keys).Select(id => id.ToString()).ToHashSet();
            var sliced = proto.EnumeratePrototypes<EntityPrototype>()
                .Where(entity => entity.TryComp<ToolRefinableComponent>(out _, factory))
                .SelectMany(entity => entity.TryComp<ToolRefinableComponent>(out var comp, factory) ? comp.RefineResult.Select(spawn => spawn.PrototypeId?.Id) : [])
                .ToHashSet();

            Assert.Multiple(() =>
            {
                foreach (var order in proto.EnumeratePrototypes<RestaurantOrderPrototype>())
                {
                    if (order.Reagent is { } reagent)
                        Assert.That(mixed.Contains(reagent.Id) || PouredDrinks.Contains(reagent.Id), $"Nothing makes {reagent}.");

                    // The broken robot also wants things that aren't cooked, like crayons.
                    if (order.Item is { } item
                        && proto.Index(item).TryComp<EdibleComponent>(out _, factory)
                        && item != "FoodTinPeachesMaint"
                        && !item.Id.StartsWith("Crayon"))
                        Assert.That(cooked.Contains(item.Id) || sliced.Contains(item.Id), $"{item} has no recipe.");
                }
            });
        });
    }

    /// <summary>
    /// Nobody can earn by carrying things from a paid vending machine to the guests.
    /// </summary>
    [Test]
    public async Task OrdersPayNoMoreThanVendingMachines()
    {
        var server = Pair.Server;
        var proto = server.ProtoMan;

        await server.WaitAssertion(() =>
        {
            var prices = new Dictionary<EntProtoId, int>();
            foreach (var tier in proto.EnumeratePrototypes<VendingPriceTierPrototype>())
            {
                foreach (var item in tier.Items)
                {
                    prices[item] = tier.Price;
                }
            }

            Assert.Multiple(() =>
            {
                foreach (var order in proto.EnumeratePrototypes<RestaurantOrderPrototype>())
                {
                    if (order.Item is { } item && prices.TryGetValue(item, out var price))
                        Assert.That(order.Price, Is.LessThanOrEqualTo(price), $"{item} is cheaper in a vending machine.");
                }
            });
        });
    }
}
