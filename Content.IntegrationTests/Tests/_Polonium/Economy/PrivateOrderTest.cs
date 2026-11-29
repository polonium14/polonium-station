using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Content.Shared.Weapons.Ranged.Components;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(PrivateOrderSystem))]
public sealed class PrivateOrderTest : GameTest
{
    private static readonly ProtoId<PrivateOrderCatalogPrototype> Catalog = "PrivateOrders";
    private static readonly ProtoId<CargoAccountPrototype> Cargo = "Cargo";
    private static readonly ProtoId<CargoProductPrototype> Candles = "ServiceCandles";
    private static readonly ProtoId<CargoProductPrototype> Lasers = "ArmoryLaser";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly EntProtoId Pallet = "CargoPalletBuy";
    private static readonly EntProtoId IdCard = "PassengerIDCard";
    private static readonly EntProtoId Mob = "MobHuman";

    /// <summary>
    /// Access that keeps a crate department-only: whoever can open it decides who gets the contents.
    /// </summary>
    private static readonly ProtoId<AccessLevelPrototype>[] RestrictedAccess = ["Security", "Armory", "Command"];

    /// <summary>
    /// Nothing the crew can order privately is a gun or a crate locked to Security or Command,
    /// every excluded category exists, and a private order never costs less than the department pays.
    /// </summary>
    [Test]
    public async Task CatalogKeepsSecurityGearDepartmentOnly()
    {
        var server = Pair.Server;
        var protoMan = server.ProtoMan;
        var compFact = server.ResolveDependency<IComponentFactory>();

        await server.WaitAssertion(() =>
        {
            var catalog = server.EntMan.System<PrivateOrderCatalogSystem>();
            var catalogProto = protoMan.Index(Catalog);
            var products = protoMan.EnumeratePrototypes<CargoProductPrototype>().ToList();

            Assert.Multiple(() =>
            {
                Assert.That(catalog.Products, Is.Not.Empty);
                Assert.That(catalog.IsAvailable(Lasers), Is.False);

                foreach (var category in catalogProto.ExcludedCategories)
                {
                    Assert.That(products.Any(p => p.Category == category), $"Excluded category {category} matches no cargo product.");
                }

                foreach (var product in catalog.Products)
                {
                    var entity = protoMan.Index(product.Product);
                    Assert.That(entity.HasComp<GunComponent>(compFact), Is.False,
                        $"{product.ID} is a gun, but can be ordered privately.");

                    if (entity.TryComp<AccessReaderComponent>(out var reader, compFact))
                    {
                        Assert.That(reader.AccessLists.Any(list => list.Any(RestrictedAccess.Contains)), Is.False,
                            $"{product.ID} opens only for Security or Command, but can be ordered privately.");
                    }

                    Assert.That(catalog.GetPrice(null, product), Is.GreaterThanOrEqualTo(product.Cost),
                        $"{product.ID} costs less privately than for a department.");
                }
            });
        });
    }

    /// <summary>
    /// A private order checks the PIN, puts the crate on a free trade station pallet, takes the price
    /// from the account and pays it to Cargo. Without a free pallet nothing is charged and no order is left behind.
    /// </summary>
    [Test]
    public async Task OrderChargesAccountAndSpawnsCrate()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var protoMan = server.ProtoMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var cargo = entMan.System<CargoSystem>();
        var orders = entMan.System<PrivateOrderSystem>();
        var catalog = entMan.System<PrivateOrderCatalogSystem>();

        Entity<PersonalBankComponent> station = default;
        EntityUid user = default;
        PersonalBankAccount account = default!;

        await server.WaitPost(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(stationUid);
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            var database = entMan.AddComponent<StationCargoOrderDatabaseComponent>(stationUid);
            database.Orders[Cargo] = new();
            station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            entMan.System<ServerStationSystem>().AddGridToStation(stationUid, map.Grid);
            cargo.TrySetBankAccount(stationUid, Cargo, 0);

            // The test grid is the trade station, with a single pallet.
            entMan.AddComponent<TradeStationComponent>(map.Grid);
            entMan.SpawnAttachedTo(Pallet, map.GridCoords);

            // Away from the pallet, which anything standing on it would block.
            var away = new MapCoordinates(new Vector2(10, 10), map.MapId);
            user = entMan.Spawn(Mob, away);
            var card = entMan.Spawn(IdCard, away);
            Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(user, card));

            var mindSystem = entMan.System<SharedMindSystem>();
            var mind = mindSystem.CreateMind(null, "Jan Kowalski");
            mindSystem.TransferTo(mind, user);
            account = bank.OpenAccount(station, "Jan Kowalski", Engineer, card, mind, null);
        });

        await server.WaitAssertion(() =>
        {
            var database = entMan.GetComponent<StationCargoOrderDatabaseComponent>(station);
            var price = catalog.GetPrice(station, protoMan.Index(Candles));
            account.Balance = price * 2;
            var wrongPin = account.Pin == "0000" ? "1111" : "0000";

            Assert.That(orders.TryOrder(station, account, Lasers, string.Empty, account.Pin, user), Is.Not.Null,
                "Weapons can't be ordered privately.");
            Assert.That(orders.TryOrder(station, account, Candles, string.Empty, wrongPin, user), Is.Not.Null,
                "A wrong PIN orders nothing.");
            Assert.That(account.Balance, Is.EqualTo(price * 2));

            Assert.That(orders.TryOrder(station, account, Candles, "na urodziny", account.Pin, user), Is.Null);
            Assert.That(account.Balance, Is.EqualTo(price));
            Assert.That(account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.PrivateOrder));
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Cargo), Is.EqualTo(price), "The whole price goes to Cargo.");

            var order = database.Orders[Cargo].Single();
            Assert.That(order.Requester, Is.EqualTo("Jan Kowalski"));
            Assert.That(order.Reason, Is.EqualTo("na urodziny"));
            Assert.That(order.NumDispatched, Is.EqualTo(1), "The crate is on the pallet.");

            // The crate now stands on the only pallet.
            Assert.That(orders.TryOrder(station, account, Candles, string.Empty, account.Pin, user), Is.Not.Null);
            Assert.That(account.Balance, Is.EqualTo(price), "Nothing is charged without a free pallet.");
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Cargo), Is.EqualTo(price));
            Assert.That(database.Orders[Cargo], Has.Count.EqualTo(1), "The failed order doesn't stay in the queue.");
        });
    }
}
