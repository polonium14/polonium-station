using System.Diagnostics.CodeAnalysis;
using Content.Server.Cargo.Systems;
using Content.Server.Stack;
using Content.Shared._Polonium.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Access.Systems;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Stacks;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Personal bank accounts: opens one for every crew member with an ID card, links cards, checks PINs
/// and moves money between accounts, cash and the outside. Every change goes through this system,
/// lands in the account's history and in the admin logs.
/// </summary>
public sealed partial class PersonalBankSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private BankCardSystem _bankCard = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    private const int MinAccountNumber = 100_000;
    private const int MaxAccountNumber = 1_000_000;
    private const int PinLength = 4;

    private readonly Dictionary<ProtoId<JobPrototype>, (int Amount, ProtoId<CargoAccountPrototype>? Account)> _salaries = new();

    private float _salaryMultiplier;
    private int _minStartingBalance;
    private TimeSpan _pinLockout;

    /// <summary>
    /// Accounts changed this tick. A payday changes every account at once, so open programs are told once
    /// per tick instead of once per change.
    /// </summary>
    private readonly HashSet<int> _changedAccounts = new();

    public override void Initialize()
    {
        base.Initialize();

        // Runs after the station record is created, so the record key is already on the ID card.
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete, after: [typeof(StationRecordsSystem)]);
        SubscribeLocalEvent<PersonalBankBriefingComponent, GetBriefingEvent>(OnGetBriefing);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        Subs.CVar(_cfg, CCVars.EconomySalaryMultiplier, value => _salaryMultiplier = value, true);
        Subs.CVar(_cfg, CCVars.EconomyMinStartingBalance, value => _minStartingBalance = value, true);
        Subs.CVar(_cfg, CCVars.EconomyPinLockout, value => _pinLockout = TimeSpan.FromMinutes(value), true);

        InitializeDepartments();
        LoadSalaries();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_changedAccounts.Count == 0)
            return;

        var ev = new PersonalBankAccountsChangedEvent(_changedAccounts);
        RaiseLocalEvent(ref ev);
        _changedAccounts.Clear();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<SalaryTierPrototype>())
            LoadSalaries();
    }

    private void LoadSalaries()
    {
        _salaries.Clear();
        foreach (var tier in _proto.EnumeratePrototypes<SalaryTierPrototype>())
        {
            foreach (var (job, account) in tier.Jobs)
            {
                if (!_salaries.TryAdd(job, (tier.Amount, account)))
                    Log.Error($"Job {job} is in more than one salary tier, {tier.ID} is ignored for it.");
            }

            foreach (var job in tier.CentralCommandJobs)
            {
                if (!_salaries.TryAdd(job, (tier.Amount, null)))
                    Log.Error($"Job {job} is in more than one salary tier, {tier.ID} is ignored for it.");
            }
        }
    }

    #region Opening accounts

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        if (args.JobId is not { } jobId
            || !_proto.HasIndex<JobPrototype>(jobId)
            || !TryComp<PersonalBankComponent>(args.Station, out var bank)
            || !_idCard.TryFindIdCard(args.Mob, out var card))
            return;

        EntityUid? mind = _mind.TryGetMind(args.Mob, out var mindId, out _) ? mindId : null;
        var recordKey = CompOrNull<StationRecordKeyStorageComponent>(card.Value)?.Key;

        var account = OpenAccount((args.Station, bank), Name(args.Mob), jobId, card.Value, mind, recordKey);

        if (mind != null && _roles.MindHasRole<JobRoleComponent>(mindId, out var jobRole))
        {
            var briefing = EnsureComp<PersonalBankBriefingComponent>(jobRole.Value);
            briefing.AccountNumber = account.Number;
            briefing.Station = args.Station;
        }
    }

    /// <summary>
    /// Opens a new account with one salary as the starting balance, but no less than
    /// <c>economy.min_starting_balance</c>, and links it to the card.
    /// </summary>
    /// <param name="station">Station whose bank keeps the account.</param>
    /// <param name="ownerName">Character name shown to people sending transfers.</param>
    /// <param name="job">Job the salary is taken from until the station record says otherwise.</param>
    /// <param name="card">ID card that opens the account.</param>
    /// <param name="mind">Owner's mind, needed to get paid.</param>
    /// <param name="recordKey">Owner's general station record.</param>
    public PersonalBankAccount OpenAccount(
        Entity<PersonalBankComponent> station,
        string ownerName,
        ProtoId<JobPrototype>? job,
        EntityUid? card,
        EntityUid? mind,
        StationRecordKey? recordKey)
    {
        var account = new PersonalBankAccount
        {
            Number = GenerateAccountNumber(),
            OwnerName = ownerName,
            Mind = mind,
            RecordKey = recordKey,
            SpawnJob = job,
            Pin = GeneratePin(),
            OpenedAt = _timing.CurTime,
        };

        station.Comp.Accounts[account.Number] = account;
        account.Balance = Math.Max(GetSalary(account).Amount, (int) Math.Round(_minStartingBalance * _salaryMultiplier));
        AddHistory(station, account, PersonalBankTransactionKind.Opened, account.Balance);

        if (card is { } cardUid)
            LinkCard(account, cardUid);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"Opened personal account {account.Number} for {ownerName} ({job}) on {ToPrettyString(station):station} with {account.Balance} spesos");

        return account;
    }

    private int GenerateAccountNumber()
    {
        while (true)
        {
            var number = _random.Next(MinAccountNumber, MaxAccountNumber);
            if (!TryGetAccount(number, out _, out _))
                return number;
        }
    }

    private string GeneratePin()
    {
        return _random.Next(0, (int) Math.Pow(10, PinLength)).ToString($"D{PinLength}");
    }

    private void LinkCard(PersonalBankAccount account, EntityUid card)
    {
        if (account.Card is { } oldCard && oldCard != card
            && TryComp<BankCardComponent>(oldCard, out var oldBankCard)
            && oldBankCard.AccountNumber == account.Number)
            _bankCard.ClearAccount(oldCard);

        account.Card = card;
        _bankCard.SetAccount(card, account.Number);
    }

    #endregion

    #region Lookup

    /// <summary>
    /// Finds an account by number on any station.
    /// </summary>
    public bool TryGetAccount(int number,
        [NotNullWhen(true)] out Entity<PersonalBankComponent>? station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        var query = EntityQueryEnumerator<PersonalBankComponent>();
        while (query.MoveNext(out var uid, out var bank))
        {
            if (!bank.Accounts.TryGetValue(number, out account))
                continue;

            station = (uid, bank);
            return true;
        }

        station = null;
        account = null;
        return false;
    }

    /// <summary>
    /// Finds the account the card opens. A card that was replaced by another one opens nothing.
    /// </summary>
    public bool TryGetCardAccount(EntityUid card,
        [NotNullWhen(true)] out Entity<PersonalBankComponent>? station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = null;
        account = null;

        return TryComp<BankCardComponent>(card, out var bankCard)
               && TryGetAccount(bankCard.AccountNumber, out station, out account)
               && account.Card == card;
    }

    /// <summary>
    /// Accounts of every ID card the user carries. Any of them counts as their own, so nobody pays themselves
    /// with a second card in their pocket.
    /// </summary>
    public HashSet<int> GetCarriedAccounts(EntityUid holder)
    {
        var own = new HashSet<int>();
        foreach (var item in _accessReader.FindPotentialAccessItems(holder))
        {
            if (_idCard.TryGetIdCard(item, out var card) && TryGetCardAccount(card.Value, out _, out var account))
                own.Add(account.Number);
        }

        return own;
    }

    /// <summary>
    /// Every account on every station.
    /// </summary>
    public IEnumerable<(Entity<PersonalBankComponent> Station, PersonalBankAccount Account)> GetAllAccounts()
    {
        var query = EntityQueryEnumerator<PersonalBankComponent>();
        while (query.MoveNext(out var uid, out var bank))
        {
            foreach (var account in bank.Accounts.Values)
            {
                yield return ((uid, bank), account);
            }
        }
    }

    /// <summary>
    /// The owner's current job: from the station record if it still exists, otherwise the job they spawned with.
    /// </summary>
    public ProtoId<JobPrototype>? GetJob(PersonalBankAccount account)
    {
        if (account.RecordKey is { } key
            && _records.TryGetRecord<GeneralStationRecord>(key, out var record)
            && _proto.HasIndex<JobPrototype>(record.JobPrototype))
            return record.JobPrototype;

        return account.SpawnJob;
    }

    /// <summary>
    /// Salary per payday for the owner's current job, with <c>economy.salary_multiplier</c> and the account's
    /// own multiplier applied, and the department account that pays it, or null when Central Command pays it directly.
    /// Jobs in no salary tier earn nothing.
    /// </summary>
    public (int Amount, ProtoId<CargoAccountPrototype>? Account) GetSalary(PersonalBankAccount account)
    {
        return GetSalary(account, account.SalaryMultiplier);
    }

    /// <summary>
    /// Salary of the owner's job before the account's own multiplier. Central Command subsidizes this much,
    /// so a raise on the accounting console comes out of the department's budget.
    /// </summary>
    public (int Amount, ProtoId<CargoAccountPrototype>? Account) GetBaseSalary(PersonalBankAccount account)
    {
        return GetSalary(account, 1f);
    }

    private (int Amount, ProtoId<CargoAccountPrototype>? Account) GetSalary(PersonalBankAccount account, float accountMultiplier)
    {
        if (GetJob(account) is not { } job || !_salaries.TryGetValue(job, out var salary))
            return (0, null);

        return ((int) Math.Round(GetUnroundedBaseSalary(account) * accountMultiplier), salary.Account);
    }

    /// <summary>
    /// Salary of the owner's job before the account's own multiplier and before rounding. Multiplied by an
    /// account multiplier and rounded, it gives the salary paid, so the accounting console can preview a raise.
    /// </summary>
    public float GetUnroundedBaseSalary(PersonalBankAccount account)
    {
        if (GetJob(account) is not { } job || !_salaries.TryGetValue(job, out var salary))
            return 0;

        return salary.Amount * _salaryMultiplier;
    }

    /// <summary>
    /// Whether the given job has a salary tier.
    /// </summary>
    public bool HasSalary(ProtoId<JobPrototype> job)
    {
        return _salaries.ContainsKey(job);
    }

    /// <summary>
    /// Whether PIN operations on the account are refused right now.
    /// </summary>
    public bool IsLocked(PersonalBankAccount account)
    {
        return _timing.CurTime < account.LockedUntil;
    }

    #endregion

    #region Operations

    /// <summary>
    /// Checks the PIN. Too many wrong PINs in a row lock the account and leave an entry in its history.
    /// </summary>
    public PersonalBankResult TryUsePin(Entity<PersonalBankComponent> station, PersonalBankAccount account, string pin, EntityUid user)
    {
        if (IsLocked(account))
            return PersonalBankResult.Locked;

        if (pin == account.Pin)
        {
            account.FailedPinAttempts = 0;
            return PersonalBankResult.Success;
        }

        account.FailedPinAttempts++;
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} entered a wrong PIN for account {account.Number} ({account.OwnerName}), attempt {account.FailedPinAttempts}");

        if (account.FailedPinAttempts < station.Comp.MaxPinAttempts)
            return PersonalBankResult.WrongPin;

        account.FailedPinAttempts = 0;
        account.LockedUntil = _timing.CurTime + _pinLockout;
        AddHistory(station, account, PersonalBankTransactionKind.PinLockout, 0);
        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"Account {account.Number} ({account.OwnerName}) locked after wrong PINs entered by {ToPrettyString(user):user}");
        return PersonalBankResult.LockedNow;
    }

    /// <summary>
    /// Moves money to another account after checking the PIN.
    /// </summary>
    /// <param name="outKind">History entry of the paying account.</param>
    /// <param name="inKind">History entry of the receiving account.</param>
    public PersonalBankResult TryTransfer(Entity<PersonalBankComponent> station,
        PersonalBankAccount from,
        int toNumber,
        int amount,
        string pin,
        EntityUid user,
        PersonalBankTransactionKind outKind = PersonalBankTransactionKind.TransferOut,
        PersonalBankTransactionKind inKind = PersonalBankTransactionKind.TransferIn)
    {
        return Transfer(station, from, toNumber, amount, true, pin, user, outKind, inKind);
    }

    /// <summary>
    /// Moves money to another account without asking for the PIN, for a NanoBank session where the PIN was
    /// already entered.
    /// </summary>
    public PersonalBankResult TryTransferUnlocked(Entity<PersonalBankComponent> station,
        PersonalBankAccount from,
        int toNumber,
        int amount,
        EntityUid user)
    {
        return Transfer(station, from, toNumber, amount, false, null, user);
    }

    /// <param name="checkPin">False only when the PIN was already entered in this session.</param>
    /// <param name="pin">The PIN to check. Null, as a client may send it, is a wrong PIN when it is checked.</param>
    private PersonalBankResult Transfer(Entity<PersonalBankComponent> station,
        PersonalBankAccount from,
        int toNumber,
        int amount,
        bool checkPin,
        string? pin,
        EntityUid user,
        PersonalBankTransactionKind outKind = PersonalBankTransactionKind.TransferOut,
        PersonalBankTransactionKind inKind = PersonalBankTransactionKind.TransferIn)
    {
        if (amount <= 0)
            return PersonalBankResult.InvalidAmount;

        if (!TryGetAccount(toNumber, out var toStation, out var to))
            return PersonalBankResult.NoRecipient;

        if (to == from)
            return PersonalBankResult.SameAccount;

        if (from.Frozen)
            return PersonalBankResult.Frozen;

        if (_timing.CurTime < from.NextTransfer)
            return PersonalBankResult.TooFast;

        if (checkPin)
        {
            var pinResult = TryUsePin(station, from, pin ?? string.Empty, user);
            if (pinResult != PersonalBankResult.Success)
                return pinResult;
        }

        if (amount > from.Balance)
            return PersonalBankResult.InsufficientFunds;

        from.NextTransfer = _timing.CurTime + station.Comp.TransferCooldown;
        from.Balance -= amount;
        to.Balance += amount;
        AddHistory(station, from, outKind, -amount, to.OwnerName);
        AddHistory(toStation.Value, to, inKind, amount, from.OwnerName);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} transferred {amount} spesos from account {from.Number} ({from.OwnerName}) to account {to.Number} ({to.OwnerName})");
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Takes cash out of the account and spawns it at <paramref name="coordinates"/>. Checks no PIN: the ATM
    /// asks for it once, when the card goes in.
    /// </summary>
    public PersonalBankResult TryWithdraw(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        int amount,
        EntityCoordinates coordinates,
        EntityUid user)
    {
        if (amount <= 0)
            return PersonalBankResult.InvalidAmount;

        if (account.Frozen)
            return PersonalBankResult.Frozen;

        if (amount > account.Balance)
            return PersonalBankResult.InsufficientFunds;

        account.Balance -= amount;
        AddHistory(station, account, PersonalBankTransactionKind.CashWithdrawal, -amount);

        var cash = _stack.SpawnAtPosition(amount, station.Comp.Currency, coordinates);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} withdrew {amount} spesos from account {account.Number} ({account.OwnerName}) as {ToPrettyString(cash):entity}");
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Pays a stack of cash into the account and deletes it. Needs no PIN.
    /// </summary>
    /// <returns>The amount deposited, or 0 if the item isn't accepted cash.</returns>
    public int TryDeposit(Entity<PersonalBankComponent> station, PersonalBankAccount account, EntityUid cash, EntityUid user)
    {
        if (!HasComp<CashComponent>(cash)
            || !TryComp<StackComponent>(cash, out var stack)
            || stack.StackTypeId != station.Comp.Currency)
            return 0;

        var amount = _stack.GetCount((cash, stack));
        if (amount <= 0)
            return 0;

        account.Balance += amount;
        AddHistory(station, account, PersonalBankTransactionKind.CashDeposit, amount);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} deposited {amount} spesos from {ToPrettyString(cash):entity} into account {account.Number} ({account.OwnerName})");
        Del(cash);
        return amount;
    }

    /// <summary>
    /// Links the account to a card that opens no account yet, so the old card stops working. Needs the PIN.
    /// </summary>
    public PersonalBankResult TryLinkCard(int number, string pin, EntityUid card, EntityUid user)
    {
        if (TryGetCardAccount(card, out _, out _))
            return PersonalBankResult.CardInUse;

        if (!TryGetAccount(number, out var station, out var account))
            return PersonalBankResult.NoRecipient;

        var pinResult = TryUsePin(station.Value, account, pin, user);
        if (pinResult != PersonalBankResult.Success)
            return pinResult;

        LinkCard(account, card);
        AddHistory(station.Value, account, PersonalBankTransactionKind.CardLinked, 0);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} linked account {account.Number} ({account.OwnerName}) to {ToPrettyString(card):entity}");
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Adds or removes money without anyone on the other side: salaries, admin corrections.
    /// </summary>
    public void AdjustBalance(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        int amount,
        PersonalBankTransactionKind kind,
        string? counterparty = null,
        int percent = 100)
    {
        account.Balance += amount;
        AddHistory(station, account, kind, amount, counterparty, percent);
    }

    /// <summary>
    /// Admin tool: lifts a PIN lockout. Lifting an active lockout leaves an entry in the account's history.
    /// </summary>
    public void Unlock(PersonalBankAccount account)
    {
        var wasLocked = IsLocked(account);
        account.LockedUntil = TimeSpan.Zero;
        account.FailedPinAttempts = 0;

        if (wasLocked && TryGetAccount(account.Number, out var station, out _))
            AddHistory(station.Value, account, PersonalBankTransactionKind.AdminUnlock, 0);
        else
            _changedAccounts.Add(account.Number); // Open windows still show the old attempts left.
    }

    /// <summary>
    /// Admin tool: gives the account a new random PIN.
    /// </summary>
    /// <returns>The new PIN.</returns>
    public string ResetPin(PersonalBankAccount account)
    {
        account.Pin = GeneratePin();
        Unlock(account);

        var ev = new PersonalBankPinResetEvent(account.Number);
        RaiseLocalEvent(ref ev);
        return account.Pin;
    }

    /// <summary>
    /// Adds a history entry. Open programs learn that the account changed at the end of the tick.
    /// </summary>
    public void AddHistory(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        PersonalBankTransactionKind kind,
        int amount,
        string? counterparty = null,
        int percent = 100)
    {
        var transaction = new PersonalBankTransaction(_gameTicker.RoundDuration(), kind, amount, counterparty, percent);
        account.History.Add(transaction);
        if (account.History.Count > station.Comp.HistoryLength)
            account.History.RemoveRange(0, account.History.Count - station.Comp.HistoryLength);

        _changedAccounts.Add(account.Number);

        var ev = new PersonalBankTransactionAddedEvent(account, transaction);
        RaiseLocalEvent(ref ev);
    }

    /// <summary>
    /// Sets the multiplier of the owner's salary. Jobs without a salary are fixed. A salary Central Command pays
    /// itself, such as the Captain's, is changed only on an admin console, which the console checks.
    /// </summary>
    /// <param name="changedBy">Name of whoever changed it, for the account's history.</param>
    public PersonalBankResult TrySetSalaryMultiplier(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        float multiplier,
        string changedBy,
        EntityUid user)
    {
        if (GetBaseSalary(account).Amount <= 0)
            return PersonalBankResult.FixedSalary;

        account.SalaryMultiplier = multiplier;
        var percent = (int) MathF.Round(multiplier * 100);
        AddHistory(station, account, PersonalBankTransactionKind.SalaryChanged, 0, changedBy, percent);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} set the salary of account {account.Number} ({account.OwnerName}) to {percent}%");
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Freezes or unfreezes the account. A frozen account pays nothing and gets no salary.
    /// </summary>
    /// <param name="changedBy">Name of whoever changed it, for the account's history.</param>
    public void SetFrozen(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        bool frozen,
        string changedBy,
        EntityUid user)
    {
        if (account.Frozen == frozen)
            return;

        account.Frozen = frozen;
        AddHistory(station, account, frozen ? PersonalBankTransactionKind.Frozen : PersonalBankTransactionKind.Unfrozen, 0, changedBy);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} {(frozen ? "froze" : "unfroze")} account {account.Number} ({account.OwnerName})");
    }

    /// <summary>
    /// Pays up to one salary in advance from the owner's department. The next paydays take it back.
    /// </summary>
    /// <param name="changedBy">Name of whoever gave it, for the account's history.</param>
    public PersonalBankResult TryGiveAdvance(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        int amount,
        string changedBy,
        EntityUid user)
    {
        if (account.Frozen)
            return PersonalBankResult.Frozen;

        if (GetSalary(account) is not { Amount: > 0, Account: { } department } salary)
            return PersonalBankResult.FixedSalary;

        if (account.AdvanceOwed > 0)
            return PersonalBankResult.AdvanceOutstanding;

        if (amount <= 0 || amount > salary.Amount)
            return PersonalBankResult.InvalidAmount;

        if (!TryComp<StationBankAccountComponent>(station, out var departments)
            || !_cargo.TryGetAccount((station, departments), department, out var balance)
            || balance < amount)
            return PersonalBankResult.DepartmentShort;

        _cargo.UpdateBankAccount((station, departments), -amount, department);
        account.AdvanceOwed = amount;
        AdjustBalance(station, account, amount, PersonalBankTransactionKind.Advance, changedBy);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} paid an advance of {amount} spesos from {department} to account {account.Number} ({account.OwnerName})");
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Takes back as much of an outstanding advance as <paramref name="salary"/> covers.
    /// </summary>
    /// <returns>How much of the salary went to the advance.</returns>
    public int RepayAdvance(Entity<PersonalBankComponent> station, PersonalBankAccount account, int salary)
    {
        var repaid = Math.Min(salary, account.AdvanceOwed);
        if (repaid <= 0)
            return 0;

        account.AdvanceOwed -= repaid;
        AdjustBalance(station, account, -repaid, PersonalBankTransactionKind.AdvanceRepaid);
        return repaid;
    }

    /// <summary>
    /// Text that explains to the player why an operation failed.
    /// </summary>
    public static LocId GetErrorLocId(PersonalBankResult result)
    {
        return result switch
        {
            PersonalBankResult.InvalidAmount => "nanobank-error-invalid-amount",
            PersonalBankResult.InsufficientFunds => "nanobank-error-insufficient-funds",
            PersonalBankResult.NoRecipient => "nanobank-error-no-recipient",
            PersonalBankResult.SameAccount => "nanobank-error-same-account",
            PersonalBankResult.TooFast => "nanobank-error-too-fast",
            PersonalBankResult.Locked => "nanobank-error-locked",
            PersonalBankResult.LockedNow => "nanobank-error-locked-now",
            PersonalBankResult.WrongPin => "nanobank-error-wrong-pin",
            PersonalBankResult.CardInUse => "nanobank-error-card-in-use",
            PersonalBankResult.Frozen => "nanobank-error-frozen",
            PersonalBankResult.FixedSalary => "nanobank-error-fixed-salary",
            PersonalBankResult.AdvanceOutstanding => "nanobank-error-advance-outstanding",
            PersonalBankResult.DepartmentShort => "nanobank-error-department-short",
            PersonalBankResult.BonusLimit => "nanobank-error-bonus-limit",
            PersonalBankResult.NotInDepartment => "nanobank-error-not-in-department",
            _ => "nanobank-error-unknown",
        };
    }

    #endregion

    private void OnGetBriefing(Entity<PersonalBankBriefingComponent> ent, ref GetBriefingEvent args)
    {
        if (!TryComp<PersonalBankComponent>(ent.Comp.Station, out var bank)
            || !bank.Accounts.TryGetValue(ent.Comp.AccountNumber, out var account))
            return;

        args.Append(Loc.GetString("personal-bank-briefing", ("number", account.Number), ("pin", account.Pin)));
    }
}

public enum PersonalBankResult : byte
{
    Success,
    InvalidAmount,
    InsufficientFunds,

    /// <summary>
    /// No account has the given number.
    /// </summary>
    NoRecipient,
    SameAccount,
    TooFast,

    /// <summary>
    /// The account was already locked before this attempt.
    /// </summary>
    Locked,

    /// <summary>
    /// This wrong PIN locked the account.
    /// </summary>
    LockedNow,
    WrongPin,

    /// <summary>
    /// The card already opens an account.
    /// </summary>
    CardInUse,

    /// <summary>
    /// The Head of Personnel froze the account.
    /// </summary>
    Frozen,

    /// <summary>
    /// Central Command pays this salary, or the job has none, so it can't be changed or advanced.
    /// </summary>
    FixedSalary,

    /// <summary>
    /// The previous advance isn't paid back yet.
    /// </summary>
    AdvanceOutstanding,

    /// <summary>
    /// The department has too little money for the advance.
    /// </summary>
    DepartmentShort,

    /// <summary>
    /// The department already paid as much in bonuses and contracts as it may in this pay cycle.
    /// </summary>
    BonusLimit,

    /// <summary>
    /// The account doesn't belong to the department.
    /// </summary>
    NotInDepartment,
}

/// <summary>
/// Raised broadcast once per tick with every personal account whose balance or history changed in it.
/// </summary>
/// <param name="Accounts">Account numbers. The set is cleared after the event, so don't keep it.</param>
[ByRefEvent]
public readonly record struct PersonalBankAccountsChangedEvent(IReadOnlySet<int> Accounts);

/// <summary>
/// Raised broadcast when an account gets a new PIN, so sessions opened with the old one end.
/// </summary>
[ByRefEvent]
public readonly record struct PersonalBankPinResetEvent(int AccountNumber);

/// <summary>
/// Raised broadcast right after an entry is added to an account's history, so the owner can be told about it.
/// </summary>
[ByRefEvent]
public readonly record struct PersonalBankTransactionAddedEvent(PersonalBankAccount Account, PersonalBankTransaction Transaction);
