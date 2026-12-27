#nullable enable
using System.Numerics;
using Content.Server._Polonium.Economy;
using Content.Server._Polonium.Xenobiology;
using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Cargo.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Station.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Polonium.Xenobiology;

public sealed partial class XenobiologyTest
{
    [Test]
    public async Task VendorSellsExtractsForMoneyOnTheCard()
    {
        const string grey = "SlimeExtractGrey";
        var coords = await CreateFloor();
        EntityUid station = default, vendor = default, scientist = default, buyer = default, extract = default;
        PersonalBankAccount account = default!;
        var cargo = SEntMan.System<CargoSystem>();

        await Server.WaitPost(() =>
        {
            station = SEntMan.Spawn();
            SEntMan.AddComponent<StationDataComponent>(station);
            SEntMan.AddComponent<StationBankAccountComponent>(station);
            var bank = SEntMan.AddComponent<PersonalBankComponent>(station);
            SEntMan.System<ServerStationSystem>().AddGridToStation(station, coords.EntityId);
            cargo.TrySetBankAccount(station, "Science", 0);

            vendor = SEntMan.SpawnEntity("SlimeExtractVendor", coords);
            _power.SetNeedsPower(vendor, false);

            scientist = SEntMan.SpawnEntity(Human, coords.Offset(new Vector2(1f, 0f)));
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(scientist, SEntMan.SpawnEntity("SciencePDA", coords), "id", force: true));

            buyer = SEntMan.SpawnEntity(Human, coords.Offset(new Vector2(0f, 1f)));
            var card = SEntMan.SpawnEntity("PassengerIDCard", coords);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(buyer, card));
            var minds = SEntMan.System<SharedMindSystem>();
            var mind = minds.CreateMind(null, "Jan Kowalski");
            minds.TransferTo(mind, buyer);
            account = SEntMan.System<PersonalBankSystem>().OpenAccount((station, bank), "Jan Kowalski", "Passenger", card, mind, null);
            account.Balance = 100;
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            extract = SEntMan.SpawnEntity(grey, coords);
            Load(buyer, extract);
            Assert.That(_container.IsEntityInContainer(extract), Is.False, "Only science stocks the machine.");

            var spent = SEntMan.SpawnEntity(grey, coords);
            SEntMan.GetComponent<SlimeExtractComponent>(spent).Uses = 0;
            Load(scientist, spent);
            Assert.That(_container.IsEntityInContainer(spent), Is.False, "Nobody wants a spent extract.");

            Load(scientist, extract);
            Assert.That(_container.IsEntityInContainer(extract));

            Send(buyer, new SlimeExtractVendorSetPriceMessage(grey, 1));
            Send(buyer, new SlimeExtractVendorTakeMessage(grey));
            Assert.That(GetPrice(), Is.EqualTo(25), "Strangers must not touch the prices.");
            Assert.That(_container.IsEntityInContainer(extract), "Strangers must not take extracts for free.");

            Send(scientist, new SlimeExtractVendorSetPriceMessage(grey, 0));
            Send(scientist, new SlimeExtractVendorSetPriceMessage(grey, 1_000_000));
            Assert.That(GetPrice(), Is.EqualTo(25), "These prices are out of range.");
            Send(scientist, new SlimeExtractVendorSetPriceMessage(grey, 101));
            Assert.That(GetPrice(), Is.EqualTo(101));

            Send(buyer, new SlimeExtractVendorBuyMessage(grey, 25));
            Assert.That(account.Balance, Is.EqualTo(100), "The buyer has not agreed to the new price.");
            Send(buyer, new SlimeExtractVendorBuyMessage(grey, 101));
            Assert.That(account.Balance, Is.EqualTo(100), "The buyer cannot afford this.");
            Assert.That(_container.IsEntityInContainer(extract));

            Send(scientist, new SlimeExtractVendorSetPriceMessage(grey, 60));
            Send(buyer, new SlimeExtractVendorBuyMessage(grey, 60));
            Assert.That(account.Balance, Is.EqualTo(40));
            Assert.That(cargo.GetBalanceFromAccount(station, "Science"), Is.EqualTo(60));
            Assert.That(SEntMan.System<SharedHandsSystem>().IsHolding(buyer, extract), "The buyer has to get the extract.");

            Send(buyer, new SlimeExtractVendorBuyMessage(grey, 60));
            Assert.That(account.Balance, Is.EqualTo(40), "Nothing is left to buy.");

            var last = SEntMan.SpawnEntity(grey, coords);
            Load(scientist, last);
            SEntMan.DeleteEntity(vendor);
            Assert.That(SEntMan.Deleted(last), Is.False, "What was in the machine has to fall out.");
        });

        int GetPrice()
        {
            return SEntMan.System<SlimeExtractVendorSystem>().GetPrice((vendor, SEntMan.GetComponent<SlimeExtractVendorComponent>(vendor)), grey);
        }

        void Load(EntityUid user, EntityUid item)
        {
            SEntMan.EventBus.RaiseLocalEvent(vendor, new InteractUsingEvent(user, item, vendor, coords));
        }

        void Send<T>(EntityUid user, T message) where T : BoundUserInterfaceMessage
        {
            message.Actor = user;
            message.Entity = SEntMan.GetNetEntity(vendor);
            message.UiKey = SlimeExtractVendorUiKey.Key;
            SEntMan.EventBus.RaiseLocalEvent(vendor, message);
        }
    }
}
