using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Station.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Runs the pay cycle. Shortly before payday (economy.payday_min_playtime, the time a newcomer needs to get paid),
/// Central Command pays every department a subsidy for the salaries its people will be owed. At payday the
/// department pays them. If the department spent the subsidy, everyone gets the same share of their salary
/// and the department radio announces it.
/// Jobs outside every department are paid by Central Command directly, in full.
/// </summary>
public sealed partial class PaydaySystem : EntitySystem
{
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedRadioSystem _radio = default!;
    [Dependency] private StationSystem _station = default!;

    private TimeSpan _interval;
    private TimeSpan _minPlaytime;
    private float _subsidyMultiplier;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<PersonalBankComponent, MapInitEvent>(OnMapInit);

        Subs.CVar(_cfg, CCVars.EconomyPaydayInterval, value => _interval = TimeSpan.FromMinutes(value), true);
        Subs.CVar(_cfg, CCVars.EconomyPaydayMinPlaytime, value => _minPlaytime = TimeSpan.FromMinutes(value), true);
        Subs.CVar(_cfg, CCVars.EconomySubsidyMultiplier, value => _subsidyMultiplier = value, true);
    }

    /// <summary>
    /// Roundstart crew spawns before this event, so the first subsidy covers all of them.
    /// </summary>
    private void OnRoundStarted(RoundStartedEvent args)
    {
        var query = EntityQueryEnumerator<PersonalBankComponent>();
        while (query.MoveNext(out var uid, out var bank))
        {
            if (!bank.CycleStarted)
                StartCycle((uid, bank));
        }
    }

    /// <summary>
    /// A station created in the middle of a round starts its cycle right away.
    /// </summary>
    private void OnMapInit(Entity<PersonalBankComponent> ent, ref MapInitEvent args)
    {
        if (_gameTicker.RunLevel == GameRunLevel.InRound)
            StartCycle(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<PersonalBankComponent>();
        while (query.MoveNext(out var uid, out var bank))
        {
            if (!bank.CycleStarted)
                continue;

            // Paid this late so the department can't spend it long before payday, and so it covers the
            // same people the payday will: anyone who joins later is too new to be paid.
            if (!bank.SubsidyPaid && curTime >= bank.NextPayday - _minPlaytime)
                PaySubsidy((uid, bank));

            if (curTime < bank.NextPayday)
                continue;

            RunPayday((uid, bank));
            StartCycle((uid, bank));
        }
    }

    /// <summary>
    /// Starts a pay cycle. The subsidy comes shortly before its payday.
    /// </summary>
    public void StartCycle(Entity<PersonalBankComponent> station)
    {
        station.Comp.CycleStarted = true;
        station.Comp.SubsidyPaid = false;
        station.Comp.BonusesPaid.Clear();
        station.Comp.BonusesRefunded.Clear();
        station.Comp.PayCycle++;
        station.Comp.NextPayday = _timing.CurTime + _interval;

        // The limits of bonuses and contracts start over, also when nobody was paid.
        var ev = new PayCycleStartedEvent(station);
        RaiseLocalEvent(ref ev);
    }

    /// <summary>
    /// Pays every department its subsidy for the people currently on the station who can be paid.
    /// </summary>
    public void PaySubsidy(Entity<PersonalBankComponent> station)
    {
        station.Comp.SubsidyPaid = true;

        if (!TryComp<StationBankAccountComponent>(station, out var departments))
            return;

        var owed = new Dictionary<ProtoId<CargoAccountPrototype>, int>();
        foreach (var account in station.Comp.Accounts.Values)
        {
            // Salaries Central Command pays directly need no subsidy, and neither does a frozen account, which
            // won't be paid. Raises from the accounting console aren't subsidized, so they cost the department.
            if (account.Frozen || !IsEligible(account, TimeSpan.Zero) || _bank.GetBaseSalary(account) is not { Amount: > 0, Account: { } department } salary)
                continue;

            owed[department] = owed.GetValueOrDefault(department) + salary.Amount;
        }

        foreach (var (department, total) in owed)
        {
            var subsidy = (int) Math.Round(total * _subsidyMultiplier);
            if (subsidy <= 0)
                continue;

            if (!_cargo.TryGetAccount((station.Owner, departments), department, out _))
            {
                Log.Warning($"{ToPrettyString(station)} has no {department} account to pay the salary subsidy into.");
                continue;
            }

            _cargo.UpdateBankAccount((station.Owner, departments), subsidy, department);
            _adminLog.Add(LogType.Economy, LogImpact.Low,
                $"Central Command paid a salary subsidy of {subsidy} spesos to {department} on {ToPrettyString(station):station}");
        }
    }

    /// <summary>
    /// Pays every eligible crew member from their department's account.
    /// </summary>
    public void RunPayday(Entity<PersonalBankComponent> station)
    {
        if (!TryComp<StationBankAccountComponent>(station, out var departments))
            return;

        var payrolls = new Dictionary<ProtoId<CargoAccountPrototype>, List<(PersonalBankAccount Account, int Salary)>>();
        var centralCommandName = Loc.GetString("payday-central-command");
        foreach (var account in station.Comp.Accounts.Values)
        {
            // A frozen account gets no salary until the Head of Personnel unfreezes it.
            if (account.Frozen || !IsEligible(account, _minPlaytime) || _bank.GetSalary(account) is not { Amount: > 0 } salary)
                continue;

            if (salary.Account is not { } department)
            {
                _bank.AdjustBalance(station, account, salary.Amount, PersonalBankTransactionKind.Salary, centralCommandName);
                _summary.Add(station, EconomyTotal.Salaries, salary.Amount);
                _adminLog.Add(LogType.Economy, LogImpact.Low,
                    $"Payday on {ToPrettyString(station):station}: Central Command paid {salary.Amount} spesos to account {account.Number} ({account.OwnerName})");
                continue;
            }

            if (!payrolls.TryGetValue(department, out var payroll))
                payrolls[department] = payroll = new();

            payroll.Add((account, salary.Amount));
        }

        foreach (var (department, payroll) in payrolls)
        {
            if (!_cargo.TryGetAccount((station.Owner, departments), department, out var balance)
                || !_proto.Resolve(department, out var departmentProto))
            {
                Log.Warning($"{ToPrettyString(station)} has no {department} account to pay salaries from.");
                continue;
            }

            var total = 0;
            foreach (var (_, salary) in payroll)
            {
                total += salary;
            }

            var share = balance <= 0 ? 0 : Math.Min(1.0, (double) balance / total);
            var percent = (int) Math.Floor(share * 100);
            var departmentName = Loc.GetString(departmentProto.Name);

            var paid = 0;
            foreach (var (account, salary) in payroll)
            {
                var amount = (int) Math.Floor(salary * share);
                var repaid = 0;
                if (amount > 0)
                {
                    _bank.AdjustBalance(station, account, amount, PersonalBankTransactionKind.Salary, departmentName, percent);
                    _summary.Add(station, EconomyTotal.Salaries, amount);

                    // The department paid the advance already, so the part that pays it back stays with the department.
                    repaid = _bank.RepayAdvance(station, account, amount);
                }
                else
                    _bank.AddHistory(station, account, PersonalBankTransactionKind.SalaryMissed, 0, departmentName, 0);

                paid += amount - repaid;
            }

            if (paid > 0)
                _cargo.UpdateBankAccount((station.Owner, departments), -paid, department);

            _adminLog.Add(LogType.Economy, share < 1 ? LogImpact.Medium : LogImpact.Low,
                $"Payday on {ToPrettyString(station):station}: {department} paid {paid} of {total} spesos to {payroll.Count} people ({percent}%)");

            if (share < 1)
                AnnounceShortfall(station, departmentProto, percent);
        }
    }

    /// <summary>
    /// Whether the owner gets paid: alive or critical, in a body that isn't in cryostorage,
    /// and in the round for at least <paramref name="minPlaytime"/>.
    /// </summary>
    public bool IsEligible(PersonalBankAccount account, TimeSpan minPlaytime)
    {
        if (_timing.CurTime - account.OpenedAt < minPlaytime
            || !TryComp<MindComponent>(account.Mind, out var mind)
            || mind.OwnedEntity is not { } body
            || !TryComp<MobStateComponent>(body, out var mobState))
            return false;

        return !_mobState.IsDead(body, mobState) && !HasComp<CryostorageContainedComponent>(body);
    }

    /// <summary>
    /// The next payday as round time, for showing in programs.
    /// </summary>
    public TimeSpan? GetNextPayday(Entity<PersonalBankComponent> station)
    {
        if (!station.Comp.CycleStarted)
            return null;

        return ToRoundTime(station.Comp.NextPayday);
    }

    /// <summary>
    /// Converts a game time to time since the round started.
    /// </summary>
    public TimeSpan ToRoundTime(TimeSpan time)
    {
        return time - _gameTicker.RoundStartTimeSpan;
    }

    private void AnnounceShortfall(EntityUid station, CargoAccountPrototype department, int percent)
    {
        // Radio needs a source on a map; the station entity itself has no position.
        if (!TryComp<StationDataComponent>(station, out var data)
            || _station.GetLargestGrid((station, data)) is not { } grid)
            return;

        var message = Loc.GetString("payday-radio-shortfall",
            ("account", Loc.GetString(department.Name)),
            ("percent", percent));
        _radio.SendRadioMessage(station, message, department.RadioChannel, grid);
    }
}

/// <summary>
/// Raised broadcast when a station starts a new pay cycle.
/// </summary>
[ByRefEvent]
public readonly record struct PayCycleStartedEvent(EntityUid Station);
