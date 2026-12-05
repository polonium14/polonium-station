using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.CartridgeLoader.Cartridges;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Mind;
using Content.Shared.PDA;
using Content.Shared.Roles;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.CartridgeLoader;

[TestFixture]
[TestOf(typeof(NanoBankCartridgeSystem))]
public sealed class NanoBankCartridgeTest : GameTest
{
    private static readonly EntProtoId Pda = "PassengerPDA";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";

    /// <summary>
    /// The PIN is entered once per session and every action needs one. Leaving the program, closing the PDA,
    /// taking the card out and a new PIN each end the session.
    /// </summary>
    [Test]
    public async Task SessionOpensWithPinAndEnds()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var loaderSystem = entMan.System<CartridgeLoaderSystem>();
        var slots = entMan.System<ItemSlotsSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            var stationUid = entMan.Spawn();
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));

            var pda = entMan.Spawn(Pda, coords);
            var card = entMan.GetComponent<PdaComponent>(pda).ContainedId!.Value;
            var owner = OpenAccount(entMan, bank, station, "Jan Kowalski", card);
            var recipient = OpenAccount(entMan, bank, station, "Anna Nowak", entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            owner.Balance = 100;
            var recipientStart = recipient.Balance;

            var user = entMan.Spawn(null, coords);
            var program = loaderSystem.TryGetProgram<NanoBankCartridgeComponent>(pda)!.Value;
            var wrongPin = owner.Pin == "0000" ? "1111" : "0000";

            Assert.Multiple(() =>
            {
                Send(entMan, program, pda, user, new NanoBankTransferMessage(recipient.Number, 10));
                Assert.That(recipient.Balance, Is.EqualTo(recipientStart), "Nothing moves before logging in.");

                Send(entMan, program, pda, user, new NanoBankLoginMessage(wrongPin));
                Assert.That(program.Comp.SessionCard, Is.Null, "A wrong PIN opens no session.");
                Assert.That(owner.FailedPinAttempts, Is.EqualTo(1), "A wrong PIN counts towards the lockout.");

                Send(entMan, program, pda, user, new NanoBankLoginMessage(owner.Pin));
                Assert.That(program.Comp.SessionCard, Is.EqualTo(card));

                Send(entMan, program, pda, user, new NanoBankTransferMessage(recipient.Number, 10));
                Assert.That(recipient.Balance, Is.EqualTo(recipientStart + 10), "A logged-in transfer needs no PIN.");

                bank.ResetPin(owner);
                Assert.That(program.Comp.SessionCard, Is.Null, "A new PIN ends the session.");

                Login(entMan, program, pda, user, owner.Pin);
                Entity<CartridgeLoaderComponent> loader = (pda, entMan.GetComponent<CartridgeLoaderComponent>(pda));
                loaderSystem.ActivateProgram(loader, program);
                loaderSystem.DeactivateProgram(loader, program);
                Assert.That(program.Comp.SessionCard, Is.Null, "Leaving the program ends the session.");

                Login(entMan, program, pda, user, owner.Pin);
                entMan.EventBus.RaiseLocalEvent(pda, new BoundUIClosedEvent(loader.Comp.UiKey, pda, user));
                Assert.That(program.Comp.SessionCard, Is.Null, "Closing the PDA ends the session.");

                Login(entMan, program, pda, user, owner.Pin);
                Assert.That(slots.TryEject(pda, PdaComponent.PdaIdSlotId, null, out _));
                var balance = recipient.Balance;
                Send(entMan, program, pda, user, new NanoBankTransferMessage(recipient.Number, 10));
                Assert.That(recipient.Balance, Is.EqualTo(balance), "Without the card the session is over.");
                Assert.That(program.Comp.SessionCard, Is.Null);
            });

            entMan.DeleteEntity(stationUid);
        });
    }

    private static void Login(IEntityManager entMan, Entity<NanoBankCartridgeComponent> program, EntityUid pda, EntityUid user, string pin)
    {
        Send(entMan, program, pda, user, new NanoBankLoginMessage(pin));
        Assert.That(program.Comp.SessionCard, Is.Not.Null);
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
        EntityUid card)
    {
        var mind = entMan.System<SharedMindSystem>().CreateMind(null, name);
        return bank.OpenAccount(station, name, Engineer, card, mind, null);
    }
}
