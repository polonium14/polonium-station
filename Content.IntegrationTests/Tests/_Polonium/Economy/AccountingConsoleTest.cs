using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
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
    private static readonly EntProtoId HoPCard = "HoPIDCard";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly EntProtoId ChiefEngineerCard = "CEIDCard";
    private static readonly EntProtoId Mob = "MobHuman";
    private static readonly EntProtoId Borg = "BorgChassisSelectable";
    private static readonly EntProtoId StationAi = "StationAiBrain";
    private static readonly ProtoId<JobPrototype> HoP = "HeadOfPersonnel";
    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly ProtoId<JobPrototype> Doctor = "MedicalDoctor";
    private static readonly ProtoId<JobPrototype> Passenger = "Passenger";
    private static readonly ProtoId<CargoAccountPrototype> Engineering = "Engineering";
    private static readonly ProtoId<CargoAccountPrototype> Medical = "Medical";

    /// <summary>
    /// Only a carried ID card with access changes accounts, full access its own one too; Central Command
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
        var hands = entMan.System<SharedHandsSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(stationUid);
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            entMan.System<ServerStationSystem>().AddGridToStation(stationUid, map.Grid);
            cargo.TrySetBankAccount(stationUid, Engineering, 1000);

            var userCoords = new MapCoordinates(new Vector2(10, 10), map.MapId);
            var user = entMan.Spawn(Mob, userCoords);
            var console = entMan.SpawnAttachedTo(Console, map.GridCoords);

            var hopCard = entMan.Spawn(HoPCard, userCoords);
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
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1f), "Nothing changes without a card.");

                var passengerCard = entMan.Spawn(PassengerCard, userCoords);
                Assert.That(hands.TryPickupAnyHand(user, passengerCard));
                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 1.5f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1f), "A card without access changes nothing.");
                Assert.That(hands.TryDrop(user, passengerCard));

                Assert.That(hands.TryPickupAnyHand(user, hopCard));

                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 1.27f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1.3f).Within(0.001f), "The multiplier is rounded to the step.");
                Assert.That(bank.GetSalary(engineer).Amount, Is.EqualTo((int) System.Math.Round(baseSalary * 1.3)));
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.SalaryChanged));

                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 9f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1.5f).Within(0.001f), "The multiplier stays in range.");

                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, float.NaN));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1.5f).Within(0.001f), "A multiplier that is not a number is ignored.");

                // Full access manages the whole crew, its holder included; department heads are tested below.
                Send(new AccountingConsoleSetFrozenMessage(hop.Number, true));
                Assert.That(hop.Frozen, Is.True, "The Head of Personnel changes their own account too.");
                Send(new AccountingConsoleSetFrozenMessage(hop.Number, false));
                Assert.That(hop.Frozen, Is.False);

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

    /// <summary>
    /// A department head sees and changes only their own department, can't freeze accounts and
    /// pays bonuses only up to the department's limit for the pay cycle.
    /// </summary>
    [Test]
    public async Task DepartmentHeadManagesOwnDepartment()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var cargo = entMan.System<CargoSystem>();
        var hands = entMan.System<SharedHandsSystem>();
        var payday = entMan.System<PaydaySystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(stationUid);
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            entMan.System<ServerStationSystem>().AddGridToStation(stationUid, map.Grid);
            cargo.TrySetBankAccount(stationUid, Engineering, 1000);
            cargo.TrySetBankAccount(stationUid, Medical, 1000);

            var userCoords = new MapCoordinates(new Vector2(10, 10), map.MapId);
            var user = entMan.Spawn(Mob, userCoords);
            var console = entMan.SpawnAttachedTo(Console, map.GridCoords);

            var engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            var doctor = OpenAccount(entMan, bank, station, "Doktor", Doctor, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            var passenger = OpenAccount(entMan, bank, station, "Pasażer", Passenger, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));

            void Send<T>(T message) where T : BoundUserInterfaceMessage
            {
                message.Actor = user;
                entMan.EventBus.RaiseLocalEvent(console, message);
            }

            Assert.Multiple(() =>
            {
                Assert.That(hands.TryPickupAnyHand(user, entMan.Spawn(ChiefEngineerCard, userCoords)));

                Send(new AccountingConsoleSetMultiplierMessage(engineer.Number, 1.2f));
                Assert.That(engineer.SalaryMultiplier, Is.EqualTo(1.2f).Within(0.001f), "The head changes salaries in their department.");

                Send(new AccountingConsoleSetMultiplierMessage(doctor.Number, 1.2f));
                Assert.That(doctor.SalaryMultiplier, Is.EqualTo(1f), "The head can't change another department.");

                Send(new AccountingConsoleSetFrozenMessage(engineer.Number, true));
                Assert.That(engineer.Frozen, Is.False, "Only full access freezes accounts.");

                // 20% of 1000 by default.
                var limit = bank.GetBonusLimit(station, Engineering);
                Assert.That(limit, Is.EqualTo(200));
                var start = engineer.Balance;
                Send(new AccountingConsoleBonusMessage(engineer.Number, 150));
                Assert.That(engineer.Balance, Is.EqualTo(start + 150));
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.Bonus));
                Assert.That(cargo.GetBalanceFromAccount(stationUid, Engineering), Is.EqualTo(850), "The department pays the bonus.");
                Assert.That(bank.GetBonusLimit(station, Engineering), Is.EqualTo(50), "Paid bonuses count towards the limit.");

                Send(new AccountingConsoleBonusMessage(engineer.Number, 100));
                Assert.That(engineer.Balance, Is.EqualTo(start + 150), "A bonus over the limit is refused.");

                var doctorStart = doctor.Balance;
                Send(new AccountingConsoleBonusMessage(doctor.Number, 10));
                Assert.That(doctor.Balance, Is.EqualTo(doctorStart), "No bonuses for another department.");

                // Someone from outside the department gets paid through a department contract instead.
                var passengerStart = passenger.Balance;
                Send(new AccountingConsoleBonusMessage(passenger.Number, 10));
                Assert.That(passenger.Balance, Is.EqualTo(passengerStart), "No bonuses for someone outside the department.");

                payday.StartCycle(station);
                Assert.That(bank.GetBonusLimit(station, Engineering), Is.EqualTo((int) (0.2 * cargo.GetBalanceFromAccount(stationUid, Engineering))),
                    "A new pay cycle resets the limit.");
            });
        });
    }

    /// <summary>
    /// Borgs and the station AI have all access themselves, but only an ID card manages accounts.
    /// </summary>
    [Test]
    public async Task SiliconsDontManageAccounts()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var accounting = entMan.System<AccountingConsoleSystem>();
        var accessReader = entMan.System<AccessReaderSystem>();
        var access = entMan.System<SharedAccessSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(stationUid);
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            entMan.System<ServerStationSystem>().AddGridToStation(stationUid, map.Grid);

            var console = entMan.SpawnAttachedTo(Console, map.GridCoords);
            var consoleComp = entMan.GetComponent<AccountingConsoleComponent>(console);
            var engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));

            Assert.Multiple(() =>
            {
                foreach (var proto in new[] { Borg, StationAi })
                {
                    var silicon = entMan.Spawn(proto, new MapCoordinates(new Vector2(10, 10), map.MapId));
                    // A borg's access is off until someone plays it.
                    access.SetAccessEnabled(silicon, true);
                    Assert.That(accessReader.FindAccessTags(silicon), Does.Contain(consoleComp.FullAccess[0]), $"{proto} should have the access itself.");
                    Assert.That(accounting.TryGetScope((console, consoleComp), silicon, out _, out _), Is.False, $"{proto} manages accounts.");

                    var message = new AccountingConsoleSetFrozenMessage(engineer.Number, true) { Actor = silicon };
                    entMan.EventBus.RaiseLocalEvent(console, message);
                    Assert.That(engineer.Frozen, Is.False, $"{proto} froze an account.");
                }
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
