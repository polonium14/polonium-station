using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Systems;
using Content.Shared.Station.Components;
using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.Stacks;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(PersonalBankSystem))]
[TestOf(typeof(PaydaySystem))]
// Polonium: the balances below count from one salary; StartingBalanceTest covers the minimum.
[EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyMinStartingBalance), 0)]
public sealed class PersonalBankTest : GameTest
{
    private const string DefaultPool = "DefaultMapPool";

    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";
    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly ProtoId<CargoAccountPrototype> Service = "Service";
    private static readonly ProtoId<CargoAccountPrototype> Engineering = "Engineering";
    private static readonly EntProtoId IdCard = "PassengerIDCard";
    private static readonly EntProtoId Mob = "MobHuman";
    private static readonly ProtoId<StackPrototype> Credit = "Credit";

    /// <summary>
    /// Jobs on the map pool that spawn without an ID card, so they never get an account.
    /// </summary>
    private static readonly HashSet<ProtoId<JobPrototype>> JobsWithoutCard = ["Borg", "StationAi"];

    /// <summary>
    /// Every job on the map pool has a salary tier, otherwise a new job would silently earn nothing.
    /// </summary>
    [Test]
    public async Task PoolJobsHaveSalaries()
    {
        var server = Pair.Server;
        var protoMan = server.ProtoMan;
        var compFact = server.ResolveDependency<IComponentFactory>();
        var jobsName = compFact.GetComponentName<StationJobsComponent>();

        await server.WaitAssertion(() =>
        {
            var bank = server.EntMan.System<PersonalBankSystem>();
            var tierJobs = new HashSet<ProtoId<JobPrototype>>();

            Assert.Multiple(() =>
            {
                foreach (var tier in protoMan.EnumeratePrototypes<SalaryTierPrototype>())
                {
                    foreach (var job in tier.Jobs.Keys.Concat(tier.CentralCommandJobs))
                    {
                        Assert.That(tierJobs.Add(job), $"Job {job} is in more than one salary tier.");
                    }
                }

                foreach (var mapId in protoMan.Index<GameMapPoolPrototype>(DefaultPool).Maps)
                {
                    foreach (var station in protoMan.Index(mapId).Stations.Values)
                    {
                        if (!station.StationComponentOverrides.TryGetComponent(jobsName, out var comp))
                            continue;

                        foreach (var job in ((StationJobsComponent) comp).SetupAvailableJobs.Keys)
                        {
                            if (JobsWithoutCard.Contains(job))
                                continue;

                            Assert.That(bank.HasSalary(job), $"Job {job} on map {mapId} has no salary tier in salaries.yml.");
                        }
                    }
                }
            });
        });
    }

    /// <summary>
    /// The cycle subsidy covers the salaries with a buffer, and payday moves the salary
    /// from the department account to the crew member.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyPaydayMinPlaytime), 0f)]
    public async Task PaydayPaysFromDepartment()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var payday = entMan.System<PaydaySystem>();
        var cargo = entMan.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var station = CreateStation(entMan);
            var account = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var salary = bank.GetSalary(account);

            Assert.That(salary.Account, Is.EqualTo(Engineering));
            Assert.That(salary.Amount, Is.EqualTo(200));
            Assert.That(account.Balance, Is.EqualTo(salary.Amount), "The account starts with one salary.");

            cargo.TrySetBankAccount(station.Owner, Engineering, 0);
            payday.PaySubsidy(station);
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(220),
                "The subsidy is 1.1 times the salaries owed.");

            payday.RunPayday(station);
            Assert.That(account.Balance, Is.EqualTo(400));
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(20));
            Assert.That(account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.Salary));
        });
    }

    /// <summary>
    /// A raise from the accounting console isn't subsidized, so it comes out of the department's budget;
    /// an advance is taken back from the next salary and that part stays with the department;
    /// a frozen account gets no salary.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyPaydayMinPlaytime), 0f)]
    public async Task RaiseAdvanceAndFreezeOnPayday()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var payday = entMan.System<PaydaySystem>();
        var cargo = entMan.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var station = CreateStation(entMan);
            var account = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var user = entMan.Spawn();

            Assert.That(bank.TrySetSalaryMultiplier(station, account, 1.5f, "Kierownik", user), Is.EqualTo(PersonalBankResult.Success));
            Assert.That(bank.GetSalary(account).Amount, Is.EqualTo(300));

            cargo.TrySetBankAccount(station.Owner, Engineering, 0);
            payday.PaySubsidy(station);
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(220),
                "The subsidy covers the salary without the raise.");

            cargo.TrySetBankAccount(station.Owner, Engineering, 1000);
            Assert.That(bank.TryGiveAdvance(station, account, 100, "Kierownik", user), Is.EqualTo(PersonalBankResult.Success));
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(900));

            var before = account.Balance;
            payday.RunPayday(station);
            Assert.That(account.Balance, Is.EqualTo(before + 300 - 100), "The advance comes out of the salary.");
            Assert.That(account.AdvanceOwed, Is.Zero);
            Assert.That(account.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.AdvanceRepaid));
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(700),
                "The department pays only the part of the salary that isn't the advance coming back.");

            bank.SetFrozen(station, account, true, "Kierownik", user);
            before = account.Balance;
            payday.RunPayday(station);
            Assert.That(account.Balance, Is.EqualTo(before), "A frozen account gets no salary.");
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(700));
        });
    }

    /// <summary>
    /// Jobs outside every department are paid by Central Command in full, without touching any station budget.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyPaydayMinPlaytime), 0f)]
    public async Task CentralCommandPaysCaptain()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var payday = entMan.System<PaydaySystem>();
        var cargo = entMan.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var station = CreateStation(entMan);
            var captain = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski", Captain);
            var salary = bank.GetSalary(captain);
            Assert.That(salary.Account, Is.Null, "Central Command pays the Captain.");
            Assert.That(salary.Amount, Is.EqualTo(500));

            cargo.TrySetBankAccount(station.Owner, Service, 0);
            payday.PaySubsidy(station);
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Service), Is.EqualTo(0), "No subsidy for a salary nobody on the station pays.");

            payday.RunPayday(station);
            Assert.That(captain.Balance, Is.EqualTo(1000));
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Service), Is.EqualTo(0));
        });
    }

    /// <summary>
    /// A department short of money pays everyone the same share, and an empty one pays nothing.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.EconomyPaydayMinPlaytime), 0f)]
    public async Task ShortDepartmentPaysShare()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var payday = entMan.System<PaydaySystem>();
        var cargo = entMan.System<CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var station = CreateStation(entMan);
            var first = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var second = OpenAccount(entMan, bank, station, map.MapId, "Anna Nowak");

            cargo.TrySetBankAccount(station.Owner, Engineering, 200);
            payday.RunPayday(station);

            Assert.That(first.Balance, Is.EqualTo(300));
            Assert.That(second.Balance, Is.EqualTo(300));
            Assert.That(first.History.Last().Percent, Is.EqualTo(50));
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(0));

            payday.RunPayday(station);
            Assert.That(first.Balance, Is.EqualTo(300), "An empty department pays nothing.");
            Assert.That(first.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.SalaryMissed));
        });
    }

    /// <summary>
    /// The subsidy comes only the minimum playtime before payday, so the department can't spend it during
    /// the cycle, and it skips frozen accounts, which won't be paid.
    /// </summary>
    [Test]
    public async Task SubsidyComesBeforePayday()
    {
        await OverrideCVar(Side.Server, CCVars.EconomyPaydayInterval, 0.2f);
        await OverrideCVar(Side.Server, CCVars.EconomyPaydayMinPlaytime, 0.1f);

        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var payday = entMan.System<PaydaySystem>();
        var cargo = entMan.System<CargoSystem>();
        var ticksPerSecond = (int) server.Timing.TickRate;

        Entity<PersonalBankComponent> station = default;
        PersonalBankAccount worker = default!;

        await server.WaitPost(() =>
        {
            station = CreateStation(entMan);
            worker = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var frozen = OpenAccount(entMan, bank, station, map.MapId, "Anna Nowak");
            bank.SetFrozen(station, frozen, true, "Kierownik", entMan.Spawn());

            cargo.TrySetBankAccount(station.Owner, Engineering, 0);
            payday.StartCycle(station);
        });

        // The cycle lasts 12 seconds and the subsidy comes 6 seconds before its end.
        await server.WaitRunTicks(3 * ticksPerSecond);
        await server.WaitAssertion(() =>
        {
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.Zero,
                "No subsidy early in the cycle.");
        });

        await server.WaitRunTicks(5 * ticksPerSecond);
        await server.WaitAssertion(() =>
        {
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(220),
                "The subsidy covers the worker, but not the frozen account.");
        });

        await server.WaitRunTicks(5 * ticksPerSecond);
        await server.WaitAssertion(() =>
        {
            Assert.That(worker.Balance, Is.EqualTo(400), "Payday came.");
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(20));
        });
    }

    /// <summary>
    /// The dead, and those who joined too recently, don't get paid.
    /// </summary>
    [Test]
    public async Task IneligibleCrewIsNotPaid()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var payday = entMan.System<PaydaySystem>();
        var cargo = entMan.System<CargoSystem>();
        var mobState = entMan.System<MobStateSystem>();

        await server.WaitAssertion(() =>
        {
            var station = CreateStation(entMan);
            var newcomer = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var dead = OpenAccount(entMan, bank, station, map.MapId, "Anna Nowak");
            dead.OpenedAt -= TimeSpan.FromHours(1);
            cargo.TrySetBankAccount(station.Owner, Engineering, 10_000);

            var body = entMan.GetComponent<MindComponent>(dead.Mind!.Value).OwnedEntity!.Value;
            mobState.ChangeMobState(body, MobState.Dead);

            payday.RunPayday(station);
            Assert.That(newcomer.Balance, Is.EqualTo(200), "Joined less than the minimum time before payday.");
            Assert.That(dead.Balance, Is.EqualTo(200), "Dead crew isn't paid.");
            Assert.That(cargo.GetBalanceFromAccount(station.Owner, Engineering), Is.EqualTo(10_000));

            Assert.That(payday.IsEligible(newcomer, TimeSpan.Zero), "Alive crew counts for the subsidy right away.");
        });
    }

    /// <summary>
    /// Transfers check the amount, the recipient and the PIN, and too many wrong PINs lock the account.
    /// </summary>
    [Test]
    public async Task TransfersAndPinLockout()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();

        await server.WaitAssertion(() =>
        {
            var station = CreateStation(entMan);
            var from = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var to = OpenAccount(entMan, bank, station, map.MapId, "Anna Nowak");
            var user = entMan.SpawnEntity(Mob, new MapCoordinates(Vector2.Zero, map.MapId));
            var wrongPin = from.Pin == "0000" ? "1111" : "0000";

            Assert.That(bank.TryTransfer(station, from, to.Number, -5, from.Pin, user), Is.EqualTo(PersonalBankResult.InvalidAmount));
            Assert.That(bank.TryTransfer(station, from, from.Number, 5, from.Pin, user), Is.EqualTo(PersonalBankResult.SameAccount));
            Assert.That(bank.TryTransfer(station, from, 99, 5, from.Pin, user), Is.EqualTo(PersonalBankResult.NoRecipient));
            Assert.That(bank.TryTransfer(station, from, to.Number, 5000, from.Pin, user), Is.EqualTo(PersonalBankResult.InsufficientFunds));

            Assert.That(bank.TryTransfer(station, from, to.Number, 50, from.Pin, user), Is.EqualTo(PersonalBankResult.Success));
            Assert.That(from.Balance, Is.EqualTo(150));
            Assert.That(to.Balance, Is.EqualTo(250));
            Assert.That(to.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.TransferIn));

            Assert.That(bank.TryUsePin(station, from, wrongPin, user), Is.EqualTo(PersonalBankResult.WrongPin));
            Assert.That(bank.TryUsePin(station, from, wrongPin, user), Is.EqualTo(PersonalBankResult.WrongPin));
            Assert.That(bank.TryUsePin(station, from, wrongPin, user), Is.EqualTo(PersonalBankResult.LockedNow));
            Assert.That(bank.TryUsePin(station, from, from.Pin, user), Is.EqualTo(PersonalBankResult.Locked),
                "A locked account refuses even the right PIN.");
            Assert.That(from.History.Last().Kind, Is.EqualTo(PersonalBankTransactionKind.PinLockout));

            bank.Unlock(from);
            Assert.That(bank.TryUsePin(station, from, from.Pin, user), Is.EqualTo(PersonalBankResult.Success));
            Assert.That(bank.TryWithdraw(station, from, 10, entMan.GetComponent<TransformComponent>(user).Coordinates, user), Is.EqualTo(PersonalBankResult.Success));
            Assert.That(from.Balance, Is.EqualTo(140));
        });
    }

    /// <summary>
    /// Cash goes in and out of the account, and linking a new card stops the old one from working.
    /// </summary>
    [Test]
    public async Task CashAndCardLinking()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        var bank = entMan.System<PersonalBankSystem>();
        var stack = entMan.System<SharedStackSystem>();

        await server.WaitAssertion(() =>
        {
            var coords = new MapCoordinates(Vector2.Zero, map.MapId);
            var station = CreateStation(entMan);
            var account = OpenAccount(entMan, bank, station, map.MapId, "Jan Kowalski");
            var user = entMan.SpawnEntity(Mob, coords);

            var cash = entMan.SpawnEntity(server.ProtoMan.Index(Credit).Spawn, coords);
            stack.SetCount((cash, null), 50);
            Assert.That(bank.TryDeposit(station, account, cash, user), Is.EqualTo(50));
            Assert.That(account.Balance, Is.EqualTo(250));
            Assert.That(entMan.Deleted(cash) || entMan.IsQueuedForDeletion(cash), "Deposited cash is used up.");

            var oldCard = account.Card!.Value;
            Assert.That(bank.TryGetCardAccount(oldCard, out _, out _));

            var newCard = entMan.SpawnEntity(IdCard, coords);
            Assert.That(bank.TryLinkCard(account.Number, account.Pin, oldCard, user), Is.EqualTo(PersonalBankResult.CardInUse));
            Assert.That(bank.TryLinkCard(account.Number, account.Pin, newCard, user), Is.EqualTo(PersonalBankResult.Success));
            Assert.That(bank.TryGetCardAccount(newCard, out _, out var linked) && linked == account);
            Assert.That(bank.TryGetCardAccount(oldCard, out _, out _), Is.False, "The old card stops working.");
            Assert.That(entMan.HasComponent<BankCardComponent>(oldCard), Is.False);
        });
    }

    private static Entity<PersonalBankComponent> CreateStation(IEntityManager entMan)
    {
        var station = entMan.Spawn();
        entMan.AddComponent<StationBankAccountComponent>(station);
        return (station, entMan.AddComponent<PersonalBankComponent>(station));
    }

    /// <summary>
    /// Opens an engineer's account for a fresh body with a mind, as if they had spawned on the station.
    /// </summary>
    private static PersonalBankAccount OpenAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        MapId mapId,
        string name,
        ProtoId<JobPrototype>? job = null)
    {
        var coords = new MapCoordinates(Vector2.Zero, mapId);
        var body = entMan.SpawnEntity(Mob, coords);
        var card = entMan.SpawnEntity(IdCard, coords);

        var mindSystem = entMan.System<SharedMindSystem>();
        var mind = mindSystem.CreateMind(null, name);
        mindSystem.TransferTo(mind, body);

        return bank.OpenAccount(station, name, job ?? Engineer, card, mind, null);
    }
}
