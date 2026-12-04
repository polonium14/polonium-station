using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.Economy;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Cargo.Components;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(PaymentTerminalSystem))]
public sealed class PaymentTerminalTest : GameTest
{
    private static readonly ProtoId<JobPrototype> Chef = "Chef";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly EntProtoId Terminal = "PaymentTerminal";
    private static readonly EntProtoId IdCard = "PassengerIDCard";
    private static readonly EntProtoId Mob = "MobHuman";

    /// <summary>
    /// Linking with a tapped card and its PIN, then a payment: whoever holds the terminal types the amount, the
    /// tapped card pays, only whoever tapped it enters the PIN, and a receipt comes out.
    /// </summary>
    [Test]
    public async Task LinkAndPay()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var system = entMan.System<PaymentTerminalSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            var station = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(station);
            var personalBank = (station, entMan.AddComponent<PersonalBankComponent>(station));

            var seller = SpawnWithAccount(entMan, bank, personalBank, coords, "Kucharz", Chef);
            var customer = SpawnWithAccount(entMan, bank, personalBank, coords, "Klient", Engineer);
            var sponsor = SpawnWithAccount(entMan, bank, personalBank, coords, "Sponsor", Engineer);

            var terminalUid = entMan.Spawn(Terminal, coords);
            var comp = entMan.GetComponent<PaymentTerminalComponent>(terminalUid);
            var terminal = (terminalUid, comp);

            system.TapCard(terminal, seller.Body, seller.Card);
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.LinkPin));

            Send(entMan, terminalUid, new PaymentTerminalPinMessage(WrongPin(seller.Account)) { Actor = seller.Body });
            Assert.That(comp.OwnerAccount, Is.Null, "A wrong PIN doesn't link the terminal.");
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.LinkPin), "A wrong PIN can be entered again.");
            Assert.That(comp.Error, Is.Not.Null);

            Send(entMan, terminalUid, new PaymentTerminalPinMessage(seller.Account.Pin) { Actor = seller.Body });
            Assert.That(comp.OwnerAccount, Is.EqualTo(seller.Account.Number));
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Idle));

            system.TapCard(terminal, customer.Body, customer.Card);
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Idle), "A card does nothing without an amount.");

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(50) { Actor = customer.Body });
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Idle), "Only whoever holds the terminal types the amount.");

            // The seller hands the terminal to a helper: the money still goes to the seller's account.
            Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(sponsor.Body, terminalUid));

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(comp.MaxAmount + 1) { Actor = sponsor.Body });
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Idle), "The amount can't go over the limit.");

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(50) { Actor = sponsor.Body });
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.AwaitingCard));
            Assert.That(comp.Amount, Is.EqualTo(50));

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(1) { Actor = customer.Body });
            Assert.That(comp.Amount, Is.EqualTo(50), "A customer can't lower the price before paying.");

            // The customer carries their own card but taps someone else's: the tapped one pays.
            system.TapCard(terminal, customer.Body, sponsor.Card);
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.AwaitingPin));
            Assert.That(comp.Customer, Is.EqualTo(customer.Body));
            Assert.That(comp.CustomerName, Is.EqualTo("Sponsor"));

            system.TapCard(terminal, seller.Body, seller.Card);
            Assert.That(comp.Customer, Is.EqualTo(customer.Body), "Another card can't take over a started payment.");

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(10) { Actor = sponsor.Body });
            Assert.That(comp.Amount, Is.EqualTo(50), "The amount can't change while the PIN is entered.");

            var sellerStart = seller.Account.Balance;
            var customerStart = customer.Account.Balance;
            var sponsorStart = sponsor.Account.Balance;

            Send(entMan, terminalUid, new PaymentTerminalPinMessage(sponsor.Account.Pin) { Actor = seller.Body });
            Assert.That(sponsor.Account.Balance, Is.EqualTo(sponsorStart), "Only whoever tapped the card enters its PIN.");

            Send(entMan, terminalUid, new PaymentTerminalPinMessage(WrongPin(sponsor.Account)) { Actor = customer.Body });
            Assert.That(sponsor.Account.Balance, Is.EqualTo(sponsorStart), "A wrong PIN pays nothing.");
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.AwaitingPin));

            // A modified client can send no PIN at all.
            Send(entMan, terminalUid, new PaymentTerminalPinMessage(null!) { Actor = customer.Body });
            Assert.That(sponsor.Account.Balance, Is.EqualTo(sponsorStart), "A missing PIN is a wrong PIN.");
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.AwaitingPin));

            Send(entMan, terminalUid, new PaymentTerminalPinMessage(sponsor.Account.Pin) { Actor = customer.Body });
            Assert.That(sponsor.Account.Balance, Is.EqualTo(sponsorStart - 50));
            Assert.That(customer.Account.Balance, Is.EqualTo(customerStart), "The carried card pays nothing.");
            Assert.That(seller.Account.Balance, Is.EqualTo(sellerStart + 50));
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Paid));
            Assert.That(sponsor.Account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.CardPayment));
            Assert.That(seller.Account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.CardSale));

            var receipts = entMan.EntityQuery<PaymentReceiptComponent>().ToList();
            Assert.That(receipts, Has.Count.EqualTo(1));
            Assert.That(receipts[0].Amount, Is.EqualTo(50));
            Assert.That(receipts[0].Seller, Is.EqualTo("Kucharz"));
            Assert.That(receipts[0].Customer, Is.EqualTo("Sponsor"));
        });
    }

    /// <summary>
    /// A refused payment keeps the amount for the next card, cancelling drops it, and only the owner's card
    /// with its PIN unlinks the terminal.
    /// </summary>
    [Test]
    public async Task RefuseCancelAndUnlink()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var system = entMan.System<PaymentTerminalSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            var station = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(station);
            var personalBank = (station, entMan.AddComponent<PersonalBankComponent>(station));

            var seller = SpawnWithAccount(entMan, bank, personalBank, coords, "Barman", Chef);
            var customer = SpawnWithAccount(entMan, bank, personalBank, coords, "Klient", Engineer);

            var terminalUid = entMan.Spawn(Terminal, coords);
            var comp = entMan.GetComponent<PaymentTerminalComponent>(terminalUid);
            var terminal = (terminalUid, comp);
            system.SetOwner(terminal, seller.Account.Number, seller.Account.OwnerName);
            Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(seller.Body, terminalUid));

            customer.Account.Balance = 5;
            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(10) { Actor = seller.Body });
            system.TapCard(terminal, customer.Body, customer.Card);
            Send(entMan, terminalUid, new PaymentTerminalPinMessage(customer.Account.Pin) { Actor = customer.Body });
            Assert.That(customer.Account.Balance, Is.EqualTo(5));
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.AwaitingCard), "A refused payment waits for another card.");
            Assert.That(comp.Amount, Is.EqualTo(10));
            Assert.That(comp.Customer, Is.Null);
            Assert.That(comp.Error, Is.Not.Null);

            Send(entMan, terminalUid, new PaymentTerminalCancelMessage { Actor = customer.Body });
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Idle));
            Assert.That(comp.Amount, Is.EqualTo(0));

            Send(entMan, terminalUid, new PaymentTerminalUnlinkMessage { Actor = customer.Body });
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.UnlinkCard));

            system.TapCard(terminal, customer.Body, customer.Card);
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.UnlinkCard), "Only the owner's card unlinks.");

            system.TapCard(terminal, seller.Body, seller.Card);
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.UnlinkPin));

            Send(entMan, terminalUid, new PaymentTerminalPinMessage(seller.Account.Pin) { Actor = seller.Body });
            Assert.That(comp.OwnerAccount, Is.Null);
            Assert.That(comp.Stage, Is.EqualTo(PaymentTerminalStage.Idle));
        });
    }

    private static string WrongPin(PersonalBankAccount account)
    {
        return account.Pin == "0000" ? "1111" : "0000";
    }

    private static void Send<T>(IEntityManager entMan, EntityUid terminal, T message) where T : BoundUserInterfaceMessage
    {
        entMan.EventBus.RaiseLocalEvent(terminal, message);
    }

    /// <summary>
    /// A body with a mind, holding an ID card that opens a fresh account.
    /// </summary>
    private static (EntityUid Body, EntityUid Card, PersonalBankAccount Account) SpawnWithAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        MapCoordinates coords,
        string name,
        ProtoId<JobPrototype> job)
    {
        var body = entMan.Spawn(Mob, coords);
        var card = entMan.Spawn(IdCard, coords);
        Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(body, card));

        var mindSystem = entMan.System<SharedMindSystem>();
        var mind = mindSystem.CreateMind(null, name);
        mindSystem.TransferTo(mind, body);

        return (body, card, bank.OpenAccount(station, name, job, card, mind, null));
    }
}
