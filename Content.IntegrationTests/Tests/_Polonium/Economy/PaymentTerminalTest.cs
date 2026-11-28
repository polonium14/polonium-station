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
    private static readonly ProtoId<StartingGearPrototype> ChefGear = "ChefGear";
    private static readonly ProtoId<StartingGearPrototype> BartenderGear = "BartenderGear";
    private static readonly EntProtoId Terminal = "PaymentTerminal";
    private static readonly EntProtoId IdCard = "PassengerIDCard";
    private static readonly EntProtoId Mob = "MobHuman";

    /// <summary>
    /// The kitchen and the bar start with a terminal, because they sell to the crew.
    /// </summary>
    [Test]
    public async Task ChefAndBartenderStartWithTerminal()
    {
        var protoMan = Pair.Server.ProtoMan;

        await Pair.Server.WaitAssertion(() =>
        {
            foreach (var gear in new[] { ChefGear, BartenderGear })
            {
                var storage = protoMan.Index(gear).Storage;
                Assert.That(storage.Values.Any(items => items.Contains(Terminal)), $"{gear} has no {Terminal}.");
            }
        });
    }

    /// <summary>
    /// The first card with its PIN takes the terminal, only the owner sets the amount up to the limit,
    /// and a customer's payment moves the money to the owner and clears the amount.
    /// </summary>
    [Test]
    public async Task LinkSetAmountAndPay()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            var station = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(station);
            var personalBank = (station, entMan.AddComponent<PersonalBankComponent>(station));

            var (seller, sellerAccount) = SpawnWithAccount(entMan, bank, personalBank, coords, "Kucharz", Chef);
            var (customer, customerAccount) = SpawnWithAccount(entMan, bank, personalBank, coords, "Klient", Engineer);

            var terminalUid = entMan.SpawnEntity(Terminal, coords);
            var terminal = entMan.GetComponent<PaymentTerminalComponent>(terminalUid);
            var wrongPin = sellerAccount.Pin == "0000" ? "1111" : "0000";

            Send(entMan, terminalUid, new PaymentTerminalLinkMessage(wrongPin) { Actor = seller });
            Assert.That(terminal.OwnerAccount, Is.Null, "A wrong PIN doesn't link the terminal.");

            Send(entMan, terminalUid, new PaymentTerminalLinkMessage(sellerAccount.Pin) { Actor = seller });
            Assert.That(terminal.OwnerAccount, Is.EqualTo(sellerAccount.Number));
            Assert.That(terminal.OwnerName, Is.EqualTo("Kucharz"));

            Send(entMan, terminalUid, new PaymentTerminalLinkMessage(customerAccount.Pin) { Actor = customer });
            Assert.That(terminal.OwnerAccount, Is.EqualTo(sellerAccount.Number), "A linked terminal can't be taken over.");

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(50) { Actor = customer });
            Assert.That(terminal.Amount, Is.EqualTo(0), "Only the owner sets the amount.");

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(terminal.MaxAmount + 1) { Actor = seller });
            Assert.That(terminal.Amount, Is.EqualTo(0), "The amount can't go over the limit.");

            Send(entMan, terminalUid, new PaymentTerminalSetAmountMessage(50) { Actor = seller });
            Assert.That(terminal.Amount, Is.EqualTo(50));

            var sellerStart = sellerAccount.Balance;
            var customerStart = customerAccount.Balance;

            Send(entMan, terminalUid, new PaymentTerminalPayMessage(sellerAccount.Pin) { Actor = seller });
            Assert.That(sellerAccount.Balance, Is.EqualTo(sellerStart), "The owner can't pay their own terminal.");

            var customerWrongPin = customerAccount.Pin == "0000" ? "1111" : "0000";
            Send(entMan, terminalUid, new PaymentTerminalPayMessage(customerWrongPin) { Actor = customer });
            Assert.That(customerAccount.Balance, Is.EqualTo(customerStart), "A wrong PIN pays nothing.");
            Assert.That(terminal.Amount, Is.EqualTo(50));

            Send(entMan, terminalUid, new PaymentTerminalPayMessage(customerAccount.Pin) { Actor = customer });
            Assert.That(customerAccount.Balance, Is.EqualTo(customerStart - 50));
            Assert.That(sellerAccount.Balance, Is.EqualTo(sellerStart + 50));
            Assert.That(terminal.Amount, Is.EqualTo(0), "The amount is cleared after a payment.");
            Assert.That(customerAccount.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.TransferOut));

            Send(entMan, terminalUid, new PaymentTerminalUnlinkMessage(sellerAccount.Pin) { Actor = seller });
            Assert.That(terminal.OwnerAccount, Is.Null);
        });
    }

    private static void Send<T>(IEntityManager entMan, EntityUid terminal, T message) where T : BoundUserInterfaceMessage
    {
        entMan.EventBus.RaiseLocalEvent(terminal, message);
    }

    /// <summary>
    /// A body with a mind, holding an ID card that opens a fresh account.
    /// </summary>
    private static (EntityUid Body, PersonalBankAccount Account) SpawnWithAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        MapCoordinates coords,
        string name,
        ProtoId<JobPrototype> job)
    {
        var body = entMan.SpawnEntity(Mob, coords);
        var card = entMan.SpawnEntity(IdCard, coords);
        Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(body, card));

        var mindSystem = entMan.System<SharedMindSystem>();
        var mind = mindSystem.CreateMind(null, name);
        mindSystem.TransferTo(mind, body);

        return (body, bank.OpenAccount(station, name, job, card, mind, null));
    }
}
