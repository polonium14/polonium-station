using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Economy;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.SlotMachine;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(EconomySummarySystem))]
public sealed class EconomySummaryTest : GameTest
{
    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly ProtoId<JobPrototype> Passenger = "Passenger";
    private static readonly EntProtoId IdCard = "PassengerIDCard";
    private static readonly EntProtoId SlotMachine = "SlotMachineSmall";

    /// <summary>
    /// The round end summary adds up the station's totals, counts slot machine spins on the station
    /// and lists the richest crew without the ones Central Command pays.
    /// </summary>
    [Test]
    public async Task RoundEndShowsTotalsAndRichestCrew()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var summary = entMan.System<EconomySummarySystem>();
        var loc = server.ResolveDependency<ILocalizationManager>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            entMan.System<ServerStationSystem>().AddGridToStation(stationUid, map.Grid);

            OpenAccount(entMan, bank, station, "Kapitan Bogacz", Captain, 9000);
            OpenAccount(entMan, bank, station, "Inżynier Oszczędny", Engineer, 3000);
            OpenAccount(entMan, bank, station, "Pasażer Średni", Passenger, 2000);
            OpenAccount(entMan, bank, station, "Pasażer Biedny", Passenger, 1000);
            OpenAccount(entMan, bank, station, "Pasażer Spłukany", Passenger, 500);

            summary.Add(stationUid, EconomyTotal.Salaries, 1200);
            summary.Add(stationUid, EconomyTotal.Vending, 35);
            summary.Add(stationUid, EconomyTotal.PrivateOrders, 550);
            summary.Add(stationUid, EconomyTotal.Terminals, 80);

            var machine = entMan.SpawnAttachedTo(SlotMachine, map.GridCoords);
            var spun = new SlotMachineSpunEvent(50, 20);
            entMan.EventBus.RaiseLocalEvent(machine, ref spun);
            spun = new SlotMachineSpunEvent(50, 0);
            entMan.EventBus.RaiseLocalEvent(machine, ref spun);

            var ev = new RoundEndTextAppendEvent();
            entMan.EventBus.RaiseEvent(EventSource.Local, ref ev);
            var text = ev.Text;

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain(loc.GetString("economy-round-end-salaries", ("amount", 1200))));
                Assert.That(text, Does.Contain(loc.GetString("economy-round-end-spending",
                    ("vending", 35), ("orders", 550), ("terminals", 80))));
                Assert.That(text, Does.Contain(loc.GetString("economy-round-end-slot-machines",
                    ("stakes", 100), ("payouts", 20))), "Both spins on the station are counted.");

                Assert.That(text, Does.Not.Contain("Kapitan Bogacz"), "Central Command pays the Captain, so the Captain isn't listed.");
                Assert.That(text, Does.Contain("Inżynier Oszczędny"));
                Assert.That(text, Does.Contain("Pasażer Biedny"));
                Assert.That(text, Does.Not.Contain("Pasażer Spłukany"), "Only the three richest are listed.");
                Assert.That(text.IndexOf("Inżynier Oszczędny"), Is.LessThan(text.IndexOf("Pasażer Średni")), "The richest comes first.");
            });
        });
    }

    private static void OpenAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        string name,
        ProtoId<JobPrototype> job,
        int balance)
    {
        var card = entMan.Spawn(IdCard, MapCoordinates.Nullspace);
        var mind = entMan.System<SharedMindSystem>().CreateMind(null, name);
        bank.OpenAccount(station, name, job, card, mind, null).Balance = balance;
    }
}
