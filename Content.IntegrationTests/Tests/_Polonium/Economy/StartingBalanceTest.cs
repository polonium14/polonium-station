using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Economy;
using Content.Shared.CCVar;
using Content.Shared.Mind;
using Content.Shared.Roles;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(PersonalBankSystem))]
public sealed class StartingBalanceTest : GameTest
{
    private static readonly ProtoId<JobPrototype> Passenger = "Passenger";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly EntProtoId IdCard = "PassengerIDCard";

    /// <summary>
    /// A new account opens with one salary, but never with less than the minimum starting balance,
    /// so low-paid jobs can afford basic items from the start.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyMinStartingBalance), 300)]
    public async Task AccountOpensWithAtLeastMinimum()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var bank = entMan.System<PersonalBankSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));

            Assert.Multiple(() =>
            {
                Assert.That(OpenAccount(entMan, bank, station, "Pasażer", Passenger).Balance, Is.EqualTo(300),
                    "A salary of 50 is lifted to the minimum.");
                Assert.That(OpenAccount(entMan, bank, station, "Inżynier", Engineer).Balance, Is.EqualTo(300),
                    "A salary of 200 is lifted to the minimum.");
                Assert.That(OpenAccount(entMan, bank, station, "Kapitan", Captain).Balance, Is.EqualTo(500),
                    "A salary above the minimum is kept.");
            });
        });
    }

    private static PersonalBankAccount OpenAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        string name,
        ProtoId<JobPrototype> job)
    {
        var card = entMan.Spawn(IdCard, MapCoordinates.Nullspace);
        var mind = entMan.System<SharedMindSystem>().CreateMind(null, name);
        return bank.OpenAccount(station, name, job, card, mind, null);
    }
}
