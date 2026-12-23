using System.Diagnostics.CodeAnalysis;
using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Station.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Fines issued by Security. A fine waits until the fined crew member pays it with their PIN; the money goes
/// to the Security department. Its issuer or the Head of Security can cancel it. A fine still unpaid at its
/// deadline expires: it can no longer be paid, and Security hears about it on its radio.
/// </summary>
public sealed partial class FineSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedRadioSystem _radio = default!;
    [Dependency] private StationSystem _station = default!;

    /// <summary>
    /// The department that receives fines.
    /// </summary>
    private static readonly ProtoId<CargoAccountPrototype> SecurityAccount = "Security";

    /// <summary>
    /// Access that may cancel any fine.
    /// </summary>
    private static readonly ProtoId<AccessLevelPrototype> HeadOfSecurityAccess = "HeadOfSecurity";

    /// <summary>
    /// How often fines are checked for their deadline. A fine expires at most this late.
    /// </summary>
    private static readonly TimeSpan ExpiryCheckInterval = TimeSpan.FromSeconds(1);

    private TimeSpan _deadline;
    private TimeSpan _nextExpiryCheck;

    /// <summary>
    /// Number of the next fine. One counter for every station, so a number finds a single fine.
    /// </summary>
    private int _nextId = 1;

    /// <summary>
    /// Fines found past their deadline, reused between checks.
    /// </summary>
    private readonly List<Fine> _expiring = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);

        Subs.CVar(_cfg, CCVars.EconomyFineDeadline, value => _deadline = TimeSpan.FromMinutes(value), true);
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent args)
    {
        _nextId = 1;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        if (curTime < _nextExpiryCheck)
            return;

        _nextExpiryCheck = curTime + ExpiryCheckInterval;

        var changed = false;
        var query = EntityQueryEnumerator<FinesComponent>();
        while (query.MoveNext(out var station, out var fines))
        {
            _expiring.Clear();
            foreach (var fine in fines.Fines.Values)
            {
                if (curTime >= fine.ExpiresAt)
                    _expiring.Add(fine);
            }

            foreach (var fine in _expiring)
            {
                Expire((station, fines), fine);
                changed = true;
            }
        }

        if (changed)
            RaiseFinesChanged();
    }

    /// <summary>
    /// Issues a fine with the given ID card. The highest fine is one salary of the fined crew member.
    /// </summary>
    /// <param name="fine">The issued fine, or null if it was refused.</param>
    /// <returns>Why the fine was refused, or null if it was issued.</returns>
    public LocId? TryIssue(EntityUid card, int accountNumber, int amount, string reason, EntityUid user, out Fine? fine)
    {
        fine = null;
        if (!_bank.TryGetAccount(accountNumber, out var station, out var account))
            return "fines-error-no-account";

        int? issuerAccount = _bank.TryGetCardAccount(card, out _, out var own) ? own.Number : null;
        if (issuerAccount == accountNumber)
            return "fines-error-own";

        reason = reason.Trim();
        if (reason.Length == 0 || reason.Length > FineEntry.MaxReasonLength)
            return "fines-error-reason";

        if (amount <= 0 || amount > _bank.GetSalary(account).Amount)
            return "fines-error-amount";

        var fines = EnsureComp<FinesComponent>(station.Value);
        var time = _gameTicker.RoundDuration();
        fine = new Fine
        {
            Id = _nextId++,
            AccountNumber = accountNumber,
            Amount = amount,
            Reason = reason,
            IssuedBy = GetCardName(card),
            IssuerAccount = issuerAccount,
            Time = time,
            Deadline = time + _deadline,
            ExpiresAt = _timing.CurTime + _deadline,
        };
        fines.Fines[fine.Id] = fine;

        _bank.AddHistory(station.Value, account, PersonalBankTransactionKind.FineIssued, 0, reason);
        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} fined account {account.Number} ({account.OwnerName}) {amount} spesos for \"{reason}\" (fine {fine.Id})");

        RaiseFinesChanged();
        return null;
    }

    /// <summary>
    /// Cancels a fine, if the ID card belongs to its issuer or has Head of Security access.
    /// </summary>
    /// <returns>Why the fine wasn't cancelled, or null if it was.</returns>
    public LocId? TryCancel(EntityUid card, int fineId, EntityUid user)
    {
        if (!TryGetFine(fineId, out var station, out var fines, out var fine))
            return "fines-error-no-fine";

        if (!CanCancel(card, fine))
            return "fines-error-cancel";

        fines.Fines.Remove(fineId);
        if (_bank.TryGetAccount(fine.AccountNumber, out var accountStation, out var account))
            _bank.AddHistory(accountStation.Value, account, PersonalBankTransactionKind.FineCancelled, 0, fine.Reason);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} cancelled fine {fine.Id} of {fine.Amount} spesos on account {fine.AccountNumber} on {ToPrettyString(station):station}");

        RaiseFinesChanged();
        return null;
    }

    /// <summary>
    /// Pays one of the account's fines without asking for the PIN, for an ATM or a NanoBank session where the PIN
    /// was already entered.
    /// A frozen account can still pay a fine.
    /// </summary>
    /// <returns>Why the payment failed, or null if the fine is paid.</returns>
    public LocId? TryPayUnlocked(Entity<PersonalBankComponent> station, PersonalBankAccount account, int fineId, EntityUid user)
    {
        if (!TryGetFine(fineId, out _, out var fines, out var fine) || fine.AccountNumber != account.Number)
            return "fines-error-no-fine";

        if (fine.Amount > account.Balance)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.InsufficientFunds);

        fines.Fines.Remove(fineId);
        _bank.AdjustBalance(station, account, -fine.Amount, PersonalBankTransactionKind.FinePaid, fine.Reason);

        // Without a Security account on the station the money leaves the round, like any fine paid to Central Command.
        if (TryComp<StationBankAccountComponent>(station, out var departments)
            && _cargo.TryGetAccount((station, departments), SecurityAccount, out _))
        {
            _cargo.UpdateBankAccount((station, departments), fine.Amount, SecurityAccount);
        }

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} paid fine {fine.Id} of {fine.Amount} spesos from account {account.Number} ({account.OwnerName})");

        RaiseFinesChanged();
        return null;
    }

    /// <summary>
    /// Unpaid fines on every station, as programs show them to the holder of <paramref name="viewerCard"/>.
    /// </summary>
    public List<FineEntry> GetFines(EntityUid? viewerCard, int? accountNumber = null)
    {
        var entries = new List<FineEntry>();
        var query = EntityQueryEnumerator<FinesComponent>();
        while (query.MoveNext(out var fines))
        {
            foreach (var fine in fines.Fines.Values)
            {
                if (accountNumber != null && fine.AccountNumber != accountNumber)
                    continue;

                entries.Add(ToEntry(fine, viewerCard != null && CanCancel(viewerCard.Value, fine)));
            }
        }

        entries.Sort((a, b) => b.Time.CompareTo(a.Time));
        return entries;
    }

    /// <summary>
    /// Fines that expired unpaid this round on every station, newest deadline first. Nobody can cancel them.
    /// </summary>
    public List<FineEntry> GetExpiredFines()
    {
        var entries = new List<FineEntry>();
        var query = EntityQueryEnumerator<FinesComponent>();
        while (query.MoveNext(out var fines))
        {
            foreach (var fine in fines.Expired)
            {
                entries.Add(ToEntry(fine, false));
            }
        }

        entries.Sort((a, b) => b.Deadline.CompareTo(a.Deadline));
        return entries;
    }

    private FineEntry ToEntry(Fine fine, bool canCancel)
    {
        return new FineEntry
        {
            Id = fine.Id,
            AccountNumber = fine.AccountNumber,
            Name = _bank.TryGetAccount(fine.AccountNumber, out _, out var account) ? account.OwnerName : string.Empty,
            Amount = fine.Amount,
            Reason = fine.Reason,
            IssuedBy = fine.IssuedBy,
            Time = fine.Time,
            Deadline = fine.Deadline,
            CanCancel = canCancel,
        };
    }

    /// <summary>
    /// Moves a fine past its deadline to the expired ones, so it can no longer be paid, and tells Security.
    /// </summary>
    private void Expire(Entity<FinesComponent> station, Fine fine)
    {
        station.Comp.Fines.Remove(fine.Id);
        station.Comp.Expired.Add(fine);

        var name = string.Empty;
        if (_bank.TryGetAccount(fine.AccountNumber, out var accountStation, out var account))
        {
            name = account.OwnerName;
            _bank.AddHistory(accountStation.Value, account, PersonalBankTransactionKind.FineExpired, 0, fine.Reason);
        }

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"Fine {fine.Id} of {fine.Amount} spesos on account {fine.AccountNumber} ({name}) expired unpaid on {ToPrettyString(station):station}");

        // Radio needs a source on a map; the station entity itself has no position.
        if (!TryComp<StationDataComponent>(station, out var data)
            || _station.GetLargestGrid((station.Owner, data)) is not { } grid
            || !_proto.TryIndex(SecurityAccount, out var department))
            return;

        var message = Loc.GetString("fines-radio-expired",
            ("name", name),
            ("amount", fine.Amount),
            ("reason", fine.Reason));
        _radio.SendRadioMessage(station, message, department.RadioChannel, grid);
    }

    private bool CanCancel(EntityUid card, Fine fine)
    {
        if (fine.IssuerAccount is { } issuer && _bank.TryGetCardAccount(card, out _, out var own) && own.Number == issuer)
            return true;

        return _accessReader.FindAccessTags(card).Contains(HeadOfSecurityAccess);
    }

    private bool TryGetFine(int fineId,
        out EntityUid station,
        [NotNullWhen(true)] out FinesComponent? fines,
        [NotNullWhen(true)] out Fine? fine)
    {
        var query = EntityQueryEnumerator<FinesComponent>();
        while (query.MoveNext(out station, out fines))
        {
            if (fines.Fines.TryGetValue(fineId, out fine))
                return true;
        }

        station = default;
        fines = null;
        fine = null;
        return false;
    }

    /// <summary>
    /// Name on an ID card as fines show it: the card's full name, or the entity name if it has none.
    /// </summary>
    public string GetCardName(EntityUid card)
    {
        return _idCard.TryGetIdCard(card, out var id) && id.Value.Comp.FullName is { } name
            ? name
            : Name(card);
    }

    private void RaiseFinesChanged()
    {
        var ev = new FinesChangedEvent();
        RaiseLocalEvent(ref ev);
    }
}

/// <summary>
/// Raised broadcast when a fine is issued, cancelled, paid or expires, so open programs refresh.
/// </summary>
[ByRefEvent]
public readonly record struct FinesChangedEvent;
