using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Mind;
using Content.Shared.Roles;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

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
    /// A fine is at most one salary and never for the issuer's own account; the fined crew member pays it with
    /// the PIN, even from a frozen account, and the money goes to Security; only the issuer or the Head of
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
                var wrongPin = engineer.Pin == "0000" ? "1111" : "0000";
                var start = engineer.Balance;
                Assert.That(fines.TryPay(station, engineer, fine.Id, wrongPin, user), Is.Not.Null, "A wrong PIN pays nothing.");
                Assert.That(fines.TryPay(station, engineer, fine.Id, engineer.Pin, user), Is.Null, "A frozen account can pay a fine.");
                Assert.That(engineer.Balance, Is.EqualTo(start - 50));
                Assert.That(cargo.GetBalanceFromAccount(stationUid, Security), Is.EqualTo(50), "The money goes to Security.");
                Assert.That(fines.GetFines(null, engineer.Number), Is.Empty);
                Assert.That(fines.TryPay(station, engineer, fine.Id, engineer.Pin, user), Is.Not.Null, "A fine is paid only once.");

                Assert.That(fines.TryIssue(officerCard, engineer.Number, 20, "śmiecenie", user, out _), Is.Null);
                var second = fines.GetFines(null, engineer.Number).Single();
                Assert.That(fines.TryCancel(hosCard, second.Id, user), Is.Null);
                Assert.That(fines.GetFines(null, engineer.Number), Is.Empty);
                Assert.That(engineer.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.FineCancelled));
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
