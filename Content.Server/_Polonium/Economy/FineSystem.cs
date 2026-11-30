using System.Diagnostics.CodeAnalysis;
using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Fines issued by Security. A fine waits until the fined crew member pays it with their PIN; the money goes
/// to the Security department. Its issuer or the Head of Security can cancel it.
/// </summary>
public sealed partial class FineSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;

    /// <summary>
    /// The department that receives fines.
    /// </summary>
    private static readonly ProtoId<CargoAccountPrototype> SecurityAccount = "Security";

    /// <summary>
    /// Access that may cancel any fine.
    /// </summary>
    private static readonly ProtoId<AccessLevelPrototype> HeadOfSecurityAccess = "HeadOfSecurity";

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
        fine = new Fine
        {
            Id = fines.NextId++,
            AccountNumber = accountNumber,
            Amount = amount,
            Reason = reason,
            IssuedBy = GetCardName(card),
            IssuerAccount = issuerAccount,
            Time = _gameTicker.RoundDuration(),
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
    /// Pays one of the account's fines after checking the PIN. A frozen account can still pay a fine.
    /// </summary>
    /// <returns>Why the payment failed, or null if the fine is paid.</returns>
    public LocId? TryPay(Entity<PersonalBankComponent> station, PersonalBankAccount account, int fineId, string pin, EntityUid user)
    {
        if (!TryGetFine(fineId, out _, out _, out var fine) || fine.AccountNumber != account.Number)
            return "fines-error-no-fine";

        var pinResult = _bank.TryUsePin(station, account, pin, user);
        if (pinResult != PersonalBankResult.Success)
            return PersonalBankSystem.GetErrorLocId(pinResult);

        return TryPayUnlocked(station, account, fineId, user);
    }

    /// <summary>
    /// Pays one of the account's fines without asking for the PIN, for an ATM where the PIN was already entered.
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

                var name = _bank.TryGetAccount(fine.AccountNumber, out _, out var account) ? account.OwnerName : string.Empty;
                entries.Add(new FineEntry
                {
                    Id = fine.Id,
                    AccountNumber = fine.AccountNumber,
                    Name = name,
                    Amount = fine.Amount,
                    Reason = fine.Reason,
                    IssuedBy = fine.IssuedBy,
                    Time = fine.Time,
                    CanCancel = viewerCard != null && CanCancel(viewerCard.Value, fine),
                });
            }
        }

        entries.Sort((a, b) => b.Time.CompareTo(a.Time));
        return entries;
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
        return _idCard.TryGetIdCard(card, out var id) && id.Comp.FullName is { } name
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
/// Raised broadcast when a fine is issued, cancelled or paid, so open programs refresh.
/// </summary>
[ByRefEvent]
public readonly record struct FinesChangedEvent;
