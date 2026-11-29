using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Containers;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.EntityTable;
using Content.Shared.Lathe.Prototypes;
using Content.Shared.Mind;
using Content.Shared.Research.Prototypes;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(AccountingConsoleSystem))]
public sealed class AccountingConsoleTest : GameTest
{
    private static readonly EntProtoId Console = "ComputerAccounting";
    private static readonly EntProtoId Board = "AccountingComputerCircuitboard";
    private static readonly EntProtoId HoPTote = "BoxHoPCircuitboards";
    private static readonly ProtoId<LatheRecipePackPrototype> ServiceBoards = "ServiceBoardsStatic";
    private static readonly EntProtoId HoPCard = "HoPIDCard";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly EntProtoId Mob = "MobHuman";
    private static readonly ProtoId<JobPrototype> HoP = "HeadOfPersonnel";
    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly ProtoId<CargoAccountPrototype> Engineering = "Engineering";

    /// <summary>
    /// The board starts in the HoP's circuit tote and the circuit imprinter can always print a spare.
    /// </summary>
    [Test]
    public async Task BoardIsObtainable()
    {
        var server = Pair.Server;
        var protoMan = server.ProtoMan;

        await server.WaitAssertion(() =>
        {
            var tote = protoMan.Index(HoPTote);
            Assert.That(tote.TryComp<EntityTableContainerFillComponent>(out var fill, server.ResolveDependency<IComponentFactory>()));
            var entityTable = server.EntMan.System<EntityTableSystem>();
            var spawns = fill!.Containers.Values.SelectMany(table => entityTable.ListSpawns(table)).Select(s => s.spawn);
            Assert.That(spawns, Does.Contain(Board), "The HoP's circuit tote has no accounting console board.");

            var recipe = protoMan.EnumeratePrototypes<LatheRecipePrototype>().Single(r => r.Result == Board);
            Assert.That(protoMan.Index(ServiceBoards).Recipes.Contains(recipe.ID), "The circuit imprinter can't print the accounting console board.");
        });
    }

    /// <summary>
    /// Only an ID card with access in the slot changes accounts, never the card's own account; Central Command
    /// salaries stay fixed; a frozen account can't pay; an advance is at most one salary and only one at a time.
    /// </summary>
    [Test]
    public async Task ConsoleChangesAccountsWithAccess()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var cargo = entMan.System<CargoSystem>();
        var slots = entMan.System<ItemSlotsSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(stationUid);
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            entMan.System<ServerStationSystem>().AddGridToStation(stationUid, map.Grid);
            cargo.TrySetBankAccount(stationUid, Engineering, 1000);

            var user = entMan.Spawn(Mob, new MapCoordinates(new Vector2(10, 10), map.MapId));
            var console = entMan.SpawnAttachedTo(Console, map.GridCoords);

            var hopCard = entMan.Spawn(HoPCard, MapCoordinates.Nullspace);
            var hop = OpenAccount(entMan, bank, station, "Kierownik", HoP, hopCard);
            var captain = OpenAccount(entMan, bank, station, "Kapitan", Captain, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            var engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            var baseSalary = bank.GetSalary(engineer).Amount;

            void Send<T>(T message) where T : BoundUserInterfaceMessage
            {
                message.Actor = user;
                entMan.EventBus.RaiseLocalEvent(console, message);
            }

            Assert.Multiple(() =>
            {
                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 1.5f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1f), "Nothing changes without a card in the slot.");

                var passengerCard = entMan.Spawn(PassengerCard, MapCoordinates.Nullspace);
                Assert.That(slots.TryInsert(console, AccountingConsoleComponent.IdSlotId, passengerCard, null));
                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 1.5f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1f), "A card without access changes nothing.");
                Assert.That(slots.TryEject(console, AccountingConsoleComponent.IdSlotId, null, out _));

                Assert.That(slots.TryInsert(console, AccountingConsoleComponent.IdSlotId, hopCard, null));

                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 1.27f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1.3f).Within(0.001f), "The multiplier is rounded to the step.");
                Assert.That(bank.GetSalary(engineer).Amount, Is.EqualTo((int) System.Math.Round(baseSalary * 1.3)));
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.SalaryChanged));

                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 9f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1.5f).Within(0.001f), "The multiplier stays in range.");

                Send(new AccountingConsoleSetFrozenMessage(hop.Number, true));
                Assert.That(hop.Frozen, Is.False, "Nobody changes the account of their own card.");

                Send(new AccountingConsoleSetMultiplierMessage(captain.Number, 1.5f));
                Assert.That(captain.SalaryMultiplier, Is.EqualTo(1f), "Central Command salaries are fixed.");
                Send(new AccountingConsoleSetFrozenMessage(captain.Number, true));
                Assert.That(captain.Frozen, Is.True, "Central Command accounts can still be frozen.");

                Send(new AccountingConsoleSetFrozenMessage(engineer.Number, true));
                Assert.That(engineer.Frozen, Is.True);
                Assert.That(bank.TryTransfer(station, engineer, hop.Number, 1, engineer.Pin, user), Is.EqualTo(PersonalBankResult.Frozen));
                Assert.That(bank.TryTransfer(station, hop, engineer.Number, 1, hop.Pin, user), Is.EqualTo(PersonalBankResult.Success),
                    "Money can still come into a frozen account.");

                var start = engineer.Balance;
                Send(new AccountingConsoleAdvanceMessage(engineer.Number, 100));
                Assert.That(engineer.Balance, Is.EqualTo(start), "A frozen account gets no advance.");
                Send(new AccountingConsoleSetFrozenMessage(engineer.Number, false));

                var salary = bank.GetSalary(engineer).Amount;
                Send(new AccountingConsoleAdvanceMessage(engineer.Number, salary + 1));
                Assert.That(engineer.AdvanceOwed, Is.Zero, "An advance is at most one salary.");

                Send(new AccountingConsoleAdvanceMessage(engineer.Number, 200));
                Assert.That(engineer.Balance, Is.EqualTo(start + 200));
                Assert.That(engineer.AdvanceOwed, Is.EqualTo(200));
                Assert.That(cargo.GetBalanceFromAccount(stationUid, Engineering), Is.EqualTo(800), "The department pays the advance.");

                Send(new AccountingConsoleAdvanceMessage(engineer.Number, 50));
                Assert.That(engineer.AdvanceOwed, Is.EqualTo(200), "Only one advance at a time.");

                Assert.That(bank.RepayAdvance(station, engineer, 150), Is.EqualTo(150));
                Assert.That(engineer.AdvanceOwed, Is.EqualTo(50));
                Assert.That(engineer.Balance, Is.EqualTo(start + 50));
            });
        });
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
