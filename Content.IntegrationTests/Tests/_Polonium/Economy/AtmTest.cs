using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Destructible;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Repairable;
using Content.Shared.Roles;
using Content.Shared.UserInterface;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(AtmSystem))]
public sealed class AtmTest : GameTest
{
    private static readonly EntProtoId Atm = "Atm";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly EntProtoId Pda = "PassengerPDA";
    private static readonly EntProtoId Mob = "MobHuman";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";

    /// <summary>
    /// The ATM takes only ID cards and serves one person at a time. The PIN opens a session; the card never comes
    /// out by hand, only with "Cancel" or "End transaction", or onto the floor when the window closes. Cash drops
    /// on the ATM and goes back in during the session, fines get paid, a frozen account withdraws nothing, wrong
    /// PINs make the ATM keep the card, a fresh card takes over the account, and a broken ATM throws the card out
    /// and refuses cards until repaired.
    /// </summary>
    [Test]
    public async Task SessionCardAndCash()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var fines = entMan.System<FineSystem>();
        var slots = entMan.System<ItemSlotsSystem>();
        var hands = entMan.System<SharedHandsSystem>();
        var ui = entMan.System<SharedUserInterfaceSystem>();

        EntityUid atm = default;
        EntityUid user = default;
        EntityUid other = default;
        EntityUid card = default;
        PersonalBankAccount account = default!;

        await server.WaitPost(() =>
        {
            var station = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(station);
            var personalBank = entMan.AddComponent<PersonalBankComponent>(station);

            user = entMan.Spawn(Mob, new MapCoordinates(Vector2.Zero, map.MapId));
            other = entMan.Spawn(Mob, new MapCoordinates(Vector2.Zero, map.MapId));
            card = entMan.Spawn(PassengerCard, MapCoordinates.Nullspace);
            var mind = entMan.System<SharedMindSystem>().CreateMind(null, "Jan Kowalski");
            account = bank.OpenAccount((station, personalBank), "Jan Kowalski", Engineer, card, mind, null);

            atm = entMan.SpawnAttachedTo(Atm, map.GridCoords);
            entMan.System<SharedPowerReceiverSystem>().SetNeedsPower(atm, false);
        });

        // The receiver only counts as powered after a power update.
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var comp = entMan.GetComponent<AtmComponent>(atm);
            var wrongPin = account.Pin == "0000" ? "1111" : "0000";
            var start = account.Balance;

            void Send<T>(T message) where T : BoundUserInterfaceMessage
            {
                message.Actor = user;
                entMan.EventBus.RaiseLocalEvent(atm, message);
            }

            Assert.Multiple(() =>
            {
                var pda = entMan.Spawn(Pda, new MapCoordinates(Vector2.Zero, map.MapId));
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, pda, null), Is.False, "The ATM takes ID cards, not PDAs.");

                ui.OpenUi(atm, AtmUiKey.Key, user);
                Assert.That(ui.IsUiOpen(atm, AtmUiKey.Key, user));
                var attempt = new ActivatableUIOpenAttemptEvent(other, true);
                entMan.EventBus.RaiseLocalEvent(atm, attempt);
                Assert.That(attempt.Cancelled, "Only one person uses the ATM at a time.");
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, card, other), Is.False,
                    "Nobody else puts a card in while the ATM is in use.");

                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, card, user));
                Assert.That(slots.TryEject(atm, AtmComponent.CardSlotId, null, out _), Is.False, "The card can't be pulled out by hand.");
                Send(new AtmWithdrawMessage(50));
                Assert.That(account.Balance, Is.EqualTo(start), "Nothing comes out before the PIN.");

                Send(new AtmEjectMessage());
                Assert.That(hands.EnumerateHeld(user), Does.Contain(card), "Cancel before the PIN gives the card back.");
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, card, user));

                Send(new AtmUnlockMessage(wrongPin));
                Send(new AtmWithdrawMessage(50));
                Assert.That(account.Balance, Is.EqualTo(start), "A wrong PIN opens nothing.");

                Send(new AtmUnlockMessage(account.Pin));
                Send(new AtmWithdrawMessage(50));
                Assert.That(account.Balance, Is.EqualTo(start - 50));
                Assert.That(account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.CashWithdrawal));
                Assert.That(entMan.HasComponent<AtmPrintingComponent>(atm), "A withdrawal starts the printing animation.");
                Assert.That(hands.EnumerateHeld(user).Any(e => entMan.HasComponent<CashComponent>(e)), Is.False,
                    "The cash comes out of the ATM, not into the hand.");

                var cash = FindCash(entMan);
                Assert.That(entMan.GetComponent<TransformComponent>(cash).Coordinates,
                    Is.EqualTo(entMan.GetComponent<TransformComponent>(atm).Coordinates), "The cash lies on the ATM.");

                var deposit = new InteractUsingEvent(other, cash, atm, entMan.GetComponent<TransformComponent>(atm).Coordinates);
                entMan.EventBus.RaiseLocalEvent(atm, deposit);
                Assert.That(account.Balance, Is.EqualTo(start - 50), "Only the person using the ATM pays in.");

                deposit = new InteractUsingEvent(user, cash, atm, entMan.GetComponent<TransformComponent>(atm).Coordinates);
                entMan.EventBus.RaiseLocalEvent(atm, deposit);
                Assert.That(deposit.Handled);
                Assert.That(account.Balance, Is.EqualTo(start), "Cash used on the ATM goes back into the account.");

                Assert.That(fines.TryIssue(entMan.Spawn(PassengerCard, MapCoordinates.Nullspace), account.Number, 30, "test", user, out _), Is.Null);
                Send(new AtmPayFineMessage(fines.GetFines(null, account.Number).Single().Id));
                Assert.That(account.Balance, Is.EqualTo(start - 30), "The session pays a fine without asking for the PIN again.");
                Assert.That(fines.GetFines(null, account.Number), Is.Empty);

                account.Frozen = true;
                Send(new AtmWithdrawMessage(10));
                Assert.That(account.Balance, Is.EqualTo(start - 30), "A frozen account withdraws nothing.");
                account.Frozen = false;

                bank.ResetPin(account);
                Send(new AtmWithdrawMessage(10));
                Assert.That(account.Balance, Is.EqualTo(start - 30), "A new PIN from an admin ends the session.");
                Assert.That(comp.CardSlot.Item, Is.EqualTo(card), "The card stays in for the new PIN.");
                Send(new AtmUnlockMessage(account.Pin));

                Send(new AtmEjectMessage());
                Assert.That(comp.CardSlot.Item, Is.Null);
                Assert.That(hands.EnumerateHeld(user), Does.Contain(card), "End transaction gives the card back into the hand.");

                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, card, user));
                Send(new AtmWithdrawMessage(10));
                Assert.That(account.Balance, Is.EqualTo(start - 30), "Putting the card back in starts a new session.");

                Send(new AtmUnlockMessage(account.Pin));
                ui.CloseUi(atm, AtmUiKey.Key, user);
                Assert.That(comp.CardSlot.Item, Is.Null, "Walking away drops the card.");
                Assert.That(hands.EnumerateHeld(user), Does.Not.Contain(card));
                Assert.That(comp.UnlockedCard, Is.Null, "Walking away ends the session.");

                ui.OpenUi(atm, AtmUiKey.Key, user);
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, card, user));
                for (var i = 0; i < 3; i++)
                {
                    Send(new AtmUnlockMessage(wrongPin));
                }

                Assert.That(bank.IsLocked(account));
                Send(new AtmEjectMessage());
                ui.CloseUi(atm, AtmUiKey.Key, user);
                Assert.That(comp.CardSlot.Item, Is.EqualTo(card), "The ATM keeps the card while wrong PINs lock the account.");

                bank.Unlock(account);
                Assert.That(account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.AdminUnlock),
                    "Lifting the lock shows in the account's history.");
                ui.OpenUi(atm, AtmUiKey.Key, user);
                Send(new AtmEjectMessage());
                Assert.That(comp.CardSlot.Item, Is.Null, "After the lock the card comes back.");

                var newCard = entMan.Spawn(PassengerCard, MapCoordinates.Nullspace);
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, newCard, user));
                Send(new AtmLinkMessage(account.Number, wrongPin));
                Assert.That(bank.TryGetCardAccount(newCard, out _, out _), Is.False, "Linking needs the PIN.");

                Send(new AtmLinkMessage(account.Number, account.Pin));
                Assert.That(bank.TryGetCardAccount(newCard, out _, out var linked) && linked == account,
                    "The new card now opens the account.");
                Assert.That(bank.TryGetCardAccount(card, out _, out _), Is.False, "The old card stops working.");
                Send(new AtmWithdrawMessage(10));
                Assert.That(account.Balance, Is.EqualTo(start - 40), "Linking with the PIN also opens the session.");

                entMan.System<SharedDestructibleSystem>().BreakEntity(atm);
                Assert.That(comp.Broken);
                Assert.That(comp.CardSlot.Item, Is.Null, "Breaking throws the card out.");
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, newCard, null), Is.False, "A broken ATM takes no card.");

                var repaired = new RepairedEvent((atm, entMan.GetComponent<RepairableComponent>(atm)), user);
                entMan.EventBus.RaiseLocalEvent(atm, ref repaired);
                Assert.That(comp.Broken, Is.False);
                Assert.That(slots.TryInsert(atm, AtmComponent.CardSlotId, newCard, null), "A repaired ATM works again.");
            });
        });
    }

    private static EntityUid FindCash(IEntityManager entMan)
    {
        var query = entMan.EntityQueryEnumerator<CashComponent>();
        Assert.That(query.MoveNext(out var cash, out _), "The ATM gave no cash.");
        return cash;
    }
}
