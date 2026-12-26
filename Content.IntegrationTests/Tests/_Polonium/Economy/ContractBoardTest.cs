using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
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
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Economy;

[TestFixture]
[TestOf(typeof(ContractBoardSystem))]
public sealed class ContractBoardTest : GameTest
{
    // The tests leave stations with accounts behind, which would show up in another test's round end summary.
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    private static readonly ProtoId<JobPrototype> Passenger = "Passenger";
    private static readonly ProtoId<CargoAccountPrototype> Engineering = "Engineering";

    /// <summary>
    /// Posting takes the reward; withdrawing an open contract returns the reward; the reward reaches
    /// whoever took the contract only when the poster confirms; an arbiter settles taken contracts of others.
    /// </summary>
    [Test]
    public async Task RewardWaitsOnTheBoard()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var contracts = entMan.System<ContractBoardSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            var user = entMan.Spawn(null, MapCoordinates.Nullspace);

            var poster = OpenAccount(entMan, bank, station, "Zleceniodawca");
            var taker = OpenAccount(entMan, bank, station, "Wykonawca");
            var arbiter = OpenAccount(entMan, bank, station, "Kierownik");
            bank.AdjustBalance(station, poster, 1000 - poster.Balance, PersonalBankTransactionKind.AdminAdjustment);
            var takerStart = taker.Balance;

            Assert.Multiple(() =>
            {
                Assert.That(contracts.TryPost(station, poster, " ", "", 100, user), Is.Not.Null, "A contract needs a title.");
                Assert.That(contracts.TryPost(station, poster, "Tanie", "", contracts.MinReward - 1, user), Is.Not.Null, "The reward has a minimum.");
                Assert.That(contracts.TryPost(station, poster, "Za drogie", "", 5000, user), Is.Not.Null, "The poster must afford it.");
                Assert.That(contracts.TryPost(station, poster, "Za drogie", "", int.MaxValue, user), Is.Not.Null, "A huge reward doesn't overflow.");
                Assert.That(poster.Balance, Is.EqualTo(1000), "Nothing is charged for a refused contract.");

                Assert.That(contracts.TryPost(station, poster, "Przynieś kawę", "Do mostka", 100, user), Is.Null);
                Assert.That(poster.Balance, Is.EqualTo(1000 - 100), "The reward leaves the account.");

                var contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contracts.TryAct(station, poster, contract.Id, contract.Revision, BankContractAction.Take, false, user), Is.Not.Null,
                    "The poster can't take their own contract.");
                Assert.That(contracts.TryAct(station, poster, contract.Id, contract.Revision, BankContractAction.Cancel, false, user), Is.Null);
                Assert.That(poster.Balance, Is.EqualTo(1000), "Withdrawing returns the whole reward.");
                Assert.That(contracts.GetContracts(stationUid), Is.Empty);

                Assert.That(contracts.TryPost(station, poster, "Napraw okno", "", 200, user), Is.Null);
                contract = contracts.GetContracts(stationUid)[0];
                var seenOpen = contract.Revision;
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Take, false, user), Is.Null);
                Assert.That(contracts.TryAct(station, poster, contract.Id, seenOpen, BankContractAction.Confirm, false, user), Is.Not.Null,
                    "Confirming refuses a contract that changed since the poster's PDA showed it.");
                Assert.That(contracts.TryAct(station, poster, contract.Id, contract.Revision, BankContractAction.Cancel, false, user), Is.Not.Null,
                    "A contract that was just taken can't be withdrawn.");
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Confirm, false, user), Is.Not.Null,
                    "Only the poster confirms.");
                Assert.That(contracts.TryAct(station, poster, contract.Id, contract.Revision, BankContractAction.Confirm, false, user), Is.Null);
                Assert.That(taker.Balance, Is.EqualTo(takerStart + 200), "The reward goes to whoever took the contract.");

                Assert.That(contracts.TryPost(station, poster, "Sporne", "", 50, user), Is.Null);
                contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Take, false, user), Is.Null);
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.PayTaker, false, user), Is.Not.Null,
                    "Only an arbiter settles disputes.");
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.PayTaker, true, user), Is.Not.Null,
                    "An arbiter can't settle their own contract.");
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.PayTaker, true, user), Is.Null);
                Assert.That(taker.Balance, Is.EqualTo(takerStart + 250));
            });
        });
    }

    /// <summary>
    /// A department's contract is paid from the department's account within the limit it shares with bonuses;
    /// whoever took it can't confirm it for the department; a withdrawn or refunded reward goes back to the department.
    /// </summary>
    [Test]
    public async Task DepartmentPaysItsContracts()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var cargo = entMan.System<CargoSystem>();
        var contracts = entMan.System<ContractBoardSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            cargo.TrySetBankAccount(stationUid, Engineering, 1000);
            var user = entMan.Spawn(null, MapCoordinates.Nullspace);

            var taker = OpenAccount(entMan, bank, station, "Pasażer");
            var arbiter = OpenAccount(entMan, bank, station, "Kierownik");
            var takerStart = taker.Balance;
            int Balance() => cargo.GetBalanceFromAccount(stationUid, Engineering);

            Assert.Multiple(() =>
            {
                Assert.That(contracts.TryPostForDepartment(station, "Nonexistent", "Zadanie", "", 50, "Szef", user), Is.Not.Null,
                    "Only real departments post contracts.");

                // 20% of 1000 by default.
                Assert.That(contracts.TryPostForDepartment(station, Engineering, "Za drogie", "", 201, "Szef", user), Is.Not.Null,
                    "The reward must fit in the limit.");
                Assert.That(Balance(), Is.EqualTo(1000), "Nothing is charged for a refused contract.");

                Assert.That(contracts.TryPostForDepartment(station, Engineering, "Napraw silnik", "", 150, "Szef", user), Is.Null);
                Assert.That(Balance(), Is.EqualTo(1000 - 150), "The department pays the reward.");
                Assert.That(bank.GetBonusLimit(station, Engineering), Is.EqualTo(200 - 150), "The contract counts towards the bonus limit.");
                Assert.That(bank.TrySpendDepartmentMoney(station, Engineering, 51), Is.EqualTo(PersonalBankResult.BonusLimit),
                    "Bonuses and contracts share one limit.");

                var contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contract.PosterAccount, Is.Null);
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Take, false, user), Is.Null,
                    "Anyone takes a department's contract in NanoBank.");
                Assert.That(contracts.TryActForDepartment(station, Engineering, contract.Id, contract.Revision, BankContractAction.Confirm,
                    new HashSet<int> { taker.Number }, user), Is.Not.Null, "Whoever took it can't confirm it for the department.");
                Assert.That(contracts.TryActForDepartment(station, "Medical", contract.Id, contract.Revision, BankContractAction.Confirm,
                    new HashSet<int>(), user), Is.Not.Null, "Another department can't confirm it.");
                Assert.That(contracts.TryActForDepartment(station, Engineering, contract.Id, contract.Revision, BankContractAction.Confirm,
                    new HashSet<int>(), user), Is.Null);
                Assert.That(taker.Balance, Is.EqualTo(takerStart + 150), "The reward goes to whoever took the contract.");

                Assert.That(contracts.TryPostForDepartment(station, Engineering, "Wolne", "", 20, "Szef", user), Is.Null);
                var before = Balance();
                var limitAfterPost = bank.GetBonusLimit(station, Engineering);
                contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contracts.TryActForDepartment(station, Engineering, contract.Id, contract.Revision, BankContractAction.Cancel,
                    new HashSet<int>(), user), Is.Null);
                Assert.That(Balance(), Is.EqualTo(before + 20), "A withdrawn reward goes back to the department.");
                Assert.That(bank.GetBonusLimit(station, Engineering), Is.EqualTo(limitAfterPost),
                    "A reward withdrawn in the same pay cycle neither frees nor raises the limit.");

                Assert.That(contracts.TryPostForDepartment(station, Engineering, "Sporne", "", 20, "Szef", user), Is.Null);
                before = Balance();
                contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Take, false, user), Is.Null);
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.RefundPoster, true, user), Is.Null);
                Assert.That(Balance(), Is.EqualTo(before + 20), "The arbiter refunds a department's contract to the department.");
                Assert.That(taker.Balance, Is.EqualTo(takerStart + 150));
            });
        });
    }

    /// <summary>
    /// Whoever took or posted a contract can't settle it as an arbiter, nor confirm a department's contract they took,
    /// even without carrying the card of the account in the contract.
    /// </summary>
    [Test]
    public async Task PartiesCantSettleWithoutTheirCard()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var cargo = entMan.System<CargoSystem>();
        var contracts = entMan.System<ContractBoardSystem>();
        var minds = entMan.System<SharedMindSystem>();

        await server.WaitAssertion(() =>
        {
            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            cargo.TrySetBankAccount(stationUid, Engineering, 1000);

            var poster = OpenAccount(entMan, bank, station, "Zleceniodawca");
            var taker = OpenAccount(entMan, bank, station, "Wykonawca");
            var arbiter = OpenAccount(entMan, bank, station, "Kierownik");
            bank.AdjustBalance(station, poster, 1000 - poster.Balance, PersonalBankTransactionKind.AdminAdjustment);

            // Bodies with their own minds, carrying no cards, so only the mind ties them to the contract.
            EntityUid Body(string name)
            {
                var body = entMan.Spawn(null, MapCoordinates.Nullspace);
                minds.TransferTo(minds.CreateMind(null, name), body);
                return body;
            }

            var posterBody = Body("Zleceniodawca");
            var takerBody = Body("Wykonawca");
            var arbiterBody = Body("Kierownik");
            var otherArbiterBody = Body("Inny kierownik");

            Assert.Multiple(() =>
            {
                Assert.That(contracts.TryPost(station, poster, "Sporne", "", 50, posterBody), Is.Null);
                var contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Take, false, takerBody), Is.Null);
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.PayTaker, true, takerBody), Is.Not.Null,
                    "An arbiter who took the contract can't pay themselves without its card.");
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.RefundPoster, true, posterBody), Is.Not.Null,
                    "An arbiter who posted the contract can't refund it to themselves without its card.");
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.RefundPoster, true, arbiterBody), Is.Null,
                    "Someone else settles it.");

                Assert.That(contracts.TryPostForDepartment(station, Engineering, "Napraw silnik", "", 50, "Szef", arbiterBody), Is.Null);
                contract = contracts.GetContracts(stationUid)[0];
                Assert.That(contracts.TryAct(station, taker, contract.Id, contract.Revision, BankContractAction.Take, false, takerBody), Is.Null);
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.PayTaker, true, arbiterBody), Is.Not.Null,
                    "An arbiter who posted a department's contract can't settle it for the taker.");
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.RefundPoster, true, arbiterBody), Is.Not.Null,
                    "An arbiter who posted a department's contract can't refund it to the department as an arbiter.");
                Assert.That(contracts.TryActForDepartment(station, Engineering, contract.Id, contract.Revision, BankContractAction.Confirm,
                    new HashSet<int>(), takerBody), Is.Not.Null, "Whoever took it can't confirm it for the department without its card.");
                Assert.That(contracts.TryAct(station, arbiter, contract.Id, contract.Revision, BankContractAction.PayTaker, true, otherArbiterBody), Is.Null,
                    "Another arbiter settles a department's contract.");
            });
        });
    }

    /// <summary>
    /// One account takes only a few contracts at once, and a contract whose taker does nothing can be withdrawn after
    /// the delay, by a person as well as by a department.
    /// </summary>
    [Test]
    public async Task TakenContractsDontHang()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;

        var bank = entMan.System<PersonalBankSystem>();
        var cargo = entMan.System<CargoSystem>();
        var contracts = entMan.System<ContractBoardSystem>();

        await server.WaitAssertion(() =>
        {
            server.CfgMan.SetCVar(CCVars.EconomyContractMaxTaken, 1);

            var stationUid = entMan.Spawn();
            entMan.AddComponent<StationBankAccountComponent>(stationUid);
            Entity<PersonalBankComponent> station = (stationUid, entMan.AddComponent<PersonalBankComponent>(stationUid));
            cargo.TrySetBankAccount(stationUid, Engineering, 1000);
            var user = entMan.Spawn(null, MapCoordinates.Nullspace);

            var poster = OpenAccount(entMan, bank, station, "Zleceniodawca");
            var taker = OpenAccount(entMan, bank, station, "Wykonawca");
            bank.AdjustBalance(station, poster, 1000 - poster.Balance, PersonalBankTransactionKind.AdminAdjustment);

            LocId? Act(PersonalBankAccount account, BankContract contract, BankContractAction action)
            {
                return contracts.TryAct(station, account, contract.Id, contract.Revision, action, false, user);
            }

            LocId? CancelForDepartment(BankContract contract)
            {
                return contracts.TryActForDepartment(station, Engineering, contract.Id, contract.Revision, BankContractAction.Cancel,
                    new HashSet<int>(), user);
            }

            Assert.Multiple(() =>
            {
                Assert.That(contracts.TryPost(station, poster, "Pierwsze", "", 100, user), Is.Null);
                Assert.That(contracts.TryPostForDepartment(station, Engineering, "Drugie", "", 100, "Szef", user), Is.Null);
                var personal = contracts.GetContracts(stationUid)[0];
                var department = contracts.GetContracts(stationUid)[1];

                Assert.That(Act(taker, personal, BankContractAction.Take), Is.Null);
                Assert.That(Act(taker, department, BankContractAction.Take), Is.Not.Null, "The limit of taken contracts is used up.");
                Assert.That(Act(poster, personal, BankContractAction.Cancel), Is.Not.Null, "The taker gets some time first.");
                Assert.That(Act(taker, personal, BankContractAction.Abandon), Is.Null);

                Assert.That(Act(taker, department, BankContractAction.Take), Is.Null, "Giving one up frees the limit.");
                Assert.That(CancelForDepartment(department), Is.Not.Null, "A department waits as well.");
                Assert.That(Act(taker, department, BankContractAction.Abandon), Is.Null);

                server.CfgMan.SetCVar(CCVars.EconomyContractWithdrawDelay, 0f);
                Assert.That(Act(taker, personal, BankContractAction.Take), Is.Null);
                Assert.That(Act(taker, personal, BankContractAction.Cancel), Is.Not.Null, "Only the poster withdraws it.");
                Assert.That(Act(poster, personal, BankContractAction.Cancel), Is.Null, "After the delay the poster withdraws it.");
                Assert.That(poster.Balance, Is.EqualTo(1000), "The whole reward comes back.");

                Assert.That(Act(taker, department, BankContractAction.Take), Is.Null);
                Assert.That(CancelForDepartment(department), Is.Null, "After the delay the department withdraws it.");
                Assert.That(cargo.GetBalanceFromAccount(stationUid, Engineering), Is.EqualTo(1000));
                Assert.That(contracts.GetContracts(stationUid), Is.Empty);
            });
        });
    }

    private static PersonalBankAccount OpenAccount(IEntityManager entMan,
        PersonalBankSystem bank,
        Entity<PersonalBankComponent> station,
        string name)
    {
        var mind = entMan.System<SharedMindSystem>().CreateMind(null, name);
        return bank.OpenAccount(station, name, Passenger, null, mind, null);
    }
}
