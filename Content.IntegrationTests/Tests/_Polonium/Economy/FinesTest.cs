using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Mind;
using Content.Shared.Roles;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(FineSystem))]
public sealed class FinesTest : GameTest
{
    private static readonly EntProtoId SecurityCard = "SecurityIDCard";
    private static readonly EntProtoId HoSCard = "HoSIDCard";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly ProtoId<JobPrototype> Officer = "SecurityOfficer";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly ProtoId<CargoAccountPrototype> Security = "Security";

    /// <summary>
    /// A fine is at most one salary and never for the issuer's own account; the fined crew member pays it,
    /// even from a frozen account, and the money goes to Security; only the issuer or the Head of
    /// Security can cancel it.
    /// </summary>
    [Test]
    public async Task IssuePayAndCancel()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var fines = entMan.System<FineSystem>();
        var cargo = entMan.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            cargo.TrySetBankAccount(stationUid, Security, 0);
            var user = entMan.Spawn();

            var officerCard = entMan.Spawn(SecurityCard, MapCoordinates.Nullspace);
            var otherCard = entMan.Spawn(SecurityCard, MapCoordinates.Nullspace);
            var hosCard = entMan.Spawn(HoSCard, MapCoordinates.Nullspace);
            var officer = OpenAccount(entMan, bank, station, "Oficer", Officer, officerCard);
            OpenAccount(entMan, bank, station, "Drugi Oficer", Officer, otherCard);
            var engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            var salary = bank.GetSalary(engineer).Amount;

            Assert.Multiple(() =>
            {
                Assert.That(fines.TryIssue(officerCard, officer.Number, 10, "test", user, out _), Is.Not.Null, "Nobody fines their own account.");
                Assert.That(fines.TryIssue(officerCard, engineer.Number, salary + 1, "za szybko", user, out _), Is.Not.Null, "A fine is at most one salary.");
                Assert.That(fines.TryIssue(officerCard, engineer.Number, 50, "   ", user, out _), Is.Not.Null, "A fine needs a reason.");

                Assert.That(fines.TryIssue(officerCard, engineer.Number, 50, "bieganie po korytarzu", user, out _), Is.Null);
                var fine = fines.GetFines(null, engineer.Number).Single();
                Assert.That(fine.Amount, Is.EqualTo(50));
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.FineIssued));

                Assert.That(fines.GetFines(otherCard).Single().CanCancel, Is.False, "Another officer can't cancel it.");
                Assert.That(fines.GetFines(officerCard).Single().CanCancel, Is.True, "The issuer can cancel it.");
                Assert.That(fines.GetFines(hosCard).Single().CanCancel, Is.True, "The Head of Security can cancel it.");
                Assert.That(fines.TryCancel(otherCard, fine.Id, user), Is.Not.Null);

                engineer.Frozen = true;
                var start = engineer.Balance;
                Assert.That(fines.TryPayUnlocked(station, engineer, fine.Id, user), Is.Null, "A frozen account can pay a fine.");
                Assert.That(engineer.Balance, Is.EqualTo(start - 50));
                Assert.That(cargo.GetBalanceFromAccount(stationUid, Security), Is.EqualTo(50), "The money goes to Security.");
                Assert.That(fines.GetFines(null, engineer.Number), Is.Empty);
                Assert.That(fines.TryPayUnlocked(station, engineer, fine.Id, user), Is.Not.Null, "A fine is paid only once.");

                Assert.That(fines.TryIssue(officerCard, engineer.Number, 20, "śmiecenie", user, out _), Is.Null);
                var second = fines.GetFines(null, engineer.Number).Single();
                Assert.That(fines.TryCancel(hosCard, second.Id, user), Is.Null);
                Assert.That(fines.GetFines(null, engineer.Number), Is.Empty);
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.FineCancelled));
            });
        });
    }

    /// <summary>
    /// Fine numbers are unique across stations, so a fine on the second station is found and paid by its number.
    /// </summary>
    [Test]
    public async Task FineNumbersUniqueAcrossStations()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var fines = entMan.System<FineSystem>();
        var cargo = entMan.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var user = entMan.Spawn();
            var officerCard = entMan.Spawn(SecurityCard, MapCoordinates.Nullspace);
            var engineers = new List<(Entity<PersonalBankComponent> Station, PersonalBankAccount Account)>();
            for (var i = 0; i < 2; i++)
            {
                var stationUid = entMan.Spawn();
                entMan.AddComponent<StationBankAccountComponent>(stationUid);
                Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
                cargo.TrySetBankAccount(stationUid, Security, 0);
                var engineer = OpenAccount(entMan, bank, station, $"Inżynier {i}", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
                engineers.Add((station, engineer));
                Assert.That(fines.TryIssue(officerCard, engineer.Number, 10, "śmiecenie", user, out _), Is.Null);
            }

            var first = fines.GetFines(null, engineers[0].Account.Number).Single();
            var second = fines.GetFines(null, engineers[1].Account.Number).Single();
            Assert.That(second.Id, Is.Not.EqualTo(first.Id), "Each fine has its own number, whatever the station.");

            var (secondStation, secondEngineer) = engineers[1];
            Assert.That(fines.TryPayUnlocked(secondStation, secondEngineer, second.Id, user), Is.Null,
                "The second station's fine is paid by its number.");
            Assert.That(fines.GetFines(null, engineers[0].Account.Number), Has.Count.EqualTo(1), "The other fine stays.");

            // The server is shared between tests, which list every station's fines.
            foreach (var (station, _) in engineers)
            {
                entMan.DeleteEntity(station);
            }
        });
    }

    /// <summary>
    /// A fine unpaid at its deadline expires: it leaves the unpaid fines, can no longer be paid, shows among
    /// the expired ones and is noted in the account history.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyFineDeadline), 0.01f)]
    public async Task UnpaidFineExpires()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var fines = entMan.System<FineSystem>();
        var timing = server.ResolveDependency<IGameTiming>();

        Entity<PersonalBankComponent> station = default;
        PersonalBankAccount engineer = default!;
        FineEntry fine = default!;
        var user = EntityUid.Invalid;
        var start = 0;

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            user = entMan.Spawn();

            var officerCard = entMan.Spawn(SecurityCard, MapCoordinates.Nullspace);
            OpenAccount(entMan, bank, station, "Oficer", Officer, officerCard);
            engineer = OpenAccount(entMan, bank, station, "Inżynier", Engineer, entMan.Spawn(PassengerCard, MapCoordinates.Nullspace));
            start = engineer.Balance;

            Assert.That(fines.TryIssue(officerCard, engineer.Number, 50, "bieganie po korytarzu", user, out _), Is.Null);
            fine = fines.GetFines(null, engineer.Number).Single();
            Assert.That(fine.Deadline - fine.Time, Is.EqualTo(TimeSpan.FromMinutes(0.01f)), "The deadline comes from the CVar.");
        });

        // The deadline is 0.6 seconds and fines are checked every second, so two seconds are enough.
        await Pair.RunTicksSync((int) Math.Ceiling(2 / timing.TickPeriod.TotalSeconds));

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(fines.GetFines(null, engineer.Number), Is.Empty, "An expired fine is no longer unpaid.");
                Assert.That(fines.GetExpiredFines().Single().Id, Is.EqualTo(fine.Id));
                Assert.That(fines.TryPayUnlocked(station, engineer, fine.Id, user), Is.Not.Null, "An expired fine can't be paid.");
                Assert.That(engineer.Balance, Is.EqualTo(start));
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.FineExpired));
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
