using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.CartridgeLoader.Cartridges;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared._Polonium.Economy;
using Content.Shared.CartridgeLoader;
using Content.Shared.Mind;
using Content.Shared.PDA;
using Content.Shared.Roles;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.CartridgeLoader;

[TestFixture]
[TestOf(typeof(FinesCartridgeSystem))]
public sealed class FinesCartridgeTest : GameTest
{
    private static readonly EntProtoId Pda = "SecurityPDA";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly ProtoId<JobPrototype> Officer = "SecurityOfficer";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";

    /// <summary>
    /// Issuing a fine in the program prints one ticket with the fine as it was issued; a refused fine prints nothing.
    /// </summary>
    [Test]
    public async Task IssuedFinePrintsTicket()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var fines = entMan.System<FineSystem>();
        var loaderSystem = entMan.System<CartridgeLoaderSystem>();

        EntityUid stationUid = default;
        EntityUid pda = default;
        EntityUid card = default;
        PersonalBankAccount engineer = default!;

        await server.WaitPost(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            stationUid = entMan.Spawn();
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));

            pda = entMan.Spawn(Pda, coords);
            card = entMan.GetComponent<PdaComponent>(pda).ContainedId!.Value;
            OpenAccount(entMan, bank, station, "Oficer", Officer, card);
            engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));

            var user = entMan.Spawn(null, coords);
            var program = loaderSystem.TryGetProgram<FinesCartridgeComponent>(pda)!.Value.Owner;
            Send(entMan, program, pda, user, new FinesIssueMessage(engineer.Number, bank.GetSalary(engineer).Amount + 1, "za dużo"));
            Send(entMan, program, pda, user, new FinesIssueMessage(engineer.Number, 40, "bieganie po korytarzu"));
        });

        await server.WaitAssertion(() =>
        {
            var tickets = entMan.EntityQuery<FineTicketComponent>().ToList();
            Assert.That(tickets, Has.Count.EqualTo(1), "Only the fine that was issued prints a ticket.");

            var ticket = tickets[0];
            var fine = fines.GetFines(null, engineer.Number).Single();
            Assert.Multiple(() =>
            {
                Assert.That(ticket.FineId, Is.EqualTo(fine.Id));
                Assert.That(ticket.AccountNumber, Is.EqualTo(engineer.Number));
                Assert.That(ticket.Name, Is.EqualTo("Inżynier"));
                Assert.That(ticket.Amount, Is.EqualTo(40));
                Assert.That(ticket.Reason, Is.EqualTo("bieganie po korytarzu"));
                Assert.That(ticket.IssuedBy, Is.EqualTo(fines.GetCardName(card)));
                Assert.That(ticket.Time, Is.EqualTo(fine.Time));
            });
        });

        // Fines live on the station and every program lists them all, so the unpaid one mustn't outlive the test.
        await server.WaitPost(() => entMan.DeleteEntity(stationUid));
    }

    /// <summary>
    /// The program lists every account to search by name, but only for an ID card with Security access.
    /// </summary>
    [Test]
    public async Task AccountsListedOnlyWithAccess()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var loaderSystem = entMan.System<CartridgeLoaderSystem>();
        var ui = entMan.System<SharedUserInterfaceSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            var stationUid = entMan.Spawn();
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));

            var pda = entMan.Spawn(Pda, coords);
            var card = entMan.GetComponent<PdaComponent>(pda).ContainedId!.Value;
            OpenAccount(entMan, bank, station, "Oficer", Officer, card);
            var engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));

            var user = entMan.Spawn(null, coords);
            var program = loaderSystem.TryGetProgram<FinesCartridgeComponent>(pda)!.Value.Owner;
            var uiKey = entMan.GetComponent<CartridgeLoaderComponent>(pda).UiKey;

            Send(entMan, program, pda, user, new FinesLookupMessage(engineer.Number));
            Assert.That(ui.TryGetUiState<FinesUiState>(pda, uiKey, out var state));
            Assert.That(state!.Accounts.Select(a => a.Name), Is.EquivalentTo(new[] { "Oficer", "Inżynier" }));
            Assert.That(state.Accounts.Single(a => a.Name == "Inżynier").Number, Is.EqualTo(engineer.Number));
            Assert.That(state.LookupName, Is.EqualTo("Inżynier"));

            entMan.DeleteEntity(card);
            Send(entMan, program, pda, user, new FinesLookupMessage(engineer.Number));
            Assert.That(ui.TryGetUiState(pda, uiKey, out state));
            Assert.That(state!.Accounts, Is.Empty, "Without access the program lists nobody.");

            entMan.DeleteEntity(stationUid);
        });
    }

    private static void Send(IEntityManager entMan, EntityUid program, EntityUid pda, EntityUid user, CartridgeMessageEvent message)
    {
        // Typed as the base class, because that's how CartridgeLoaderSystem relays it to the program.
        message.LoaderUid = entMan.GetNetEntity(pda);
        message.Actor = user;
        entMan.EventBus.RaiseLocalEvent(program, message);
    }

    private static PersonalBankAccount OpenAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        string name,
        ProtoId<JobPrototype> job,
        EntityUid card)
    {
        var mind = entMan.System<SharedMindSystem>().CreateMind(null, name);
        return bank.OpenAccount(station, name, job, card, mind, null);
    }
}
