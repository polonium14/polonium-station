using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Station.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// The accounting console: lists the personal accounts of its station and lets whoever has the console's access
/// on the inserted ID card change salaries, freeze accounts and pay advances. Nobody can change their own account.
/// An admin console needs no card and works with the accounts of every station.
/// </summary>
public sealed partial class AccountingConsoleSystem : SharedAccountingConsoleSystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AccountingConsoleComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<AccountingConsoleComponent, EntInsertedIntoContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AccountingConsoleComponent, EntRemovedFromContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleSelectMessage>(OnSelect);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleSetMultiplierMessage>(OnSetMultiplier);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleSetFrozenMessage>(OnSetFrozen);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleAdvanceMessage>(OnAdvance);
        SubscribeLocalEvent<PersonalBankAccountsChangedEvent>(OnAccountsChanged);
    }

    private void OnUiOpened(Entity<AccountingConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent, null);
    }

    private void OnCardChanged<T>(Entity<AccountingConsoleComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (args.Container.ID == AccountingConsoleComponent.IdSlotId)
            UpdateUi(ent, null);
    }

    private void OnAccountsChanged(ref PersonalBankAccountsChangedEvent args)
    {
        var query = EntityQueryEnumerator<AccountingConsoleComponent>();
        while (query.MoveNext(out var uid, out var console))
        {
            if (_ui.IsUiOpen(uid, AccountingConsoleUiKey.Key))
                UpdateUi((uid, console), null);
        }
    }

    private void OnSelect(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleSelectMessage args)
    {
        LocId? error = null;
        if (TryGetStationAccount(ent, args.Account, out _, out _))
            ent.Comp.SelectedAccount = args.Account;
        else
            error = "accounting-console-error-no-account";

        UpdateUi(ent, error);
    }

    private void OnSetMultiplier(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleSetMultiplierMessage args)
    {
        // NaN gets through the clamp, because every comparison with it is false.
        if (!float.IsFinite(args.Multiplier))
        {
            Log.Info($"{ToPrettyString(args.Actor)} sent salary multiplier {args.Multiplier} to {ToPrettyString(ent)}, ignored");
            return;
        }

        var error = TryGetTarget(ent, args.Account, out var station, out var account, out var changedBy);
        if (error == null)
        {
            var result = _bank.TrySetSalaryMultiplier(station, account!, ClampMultiplier(ent.Comp, args.Multiplier), changedBy, args.Actor);
            error = ToError(result);
        }

        UpdateUi(ent, error);
    }

    private void OnSetFrozen(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleSetFrozenMessage args)
    {
        var error = TryGetTarget(ent, args.Account, out var station, out var account, out var changedBy);
        if (error == null)
            _bank.SetFrozen(station, account!, args.Frozen, changedBy, args.Actor);

        UpdateUi(ent, error);
    }

    private void OnAdvance(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleAdvanceMessage args)
    {
        var error = TryGetTarget(ent, args.Account, out var station, out var account, out var changedBy);
        if (error == null)
        {
            var result = _bank.TryGiveAdvance(station, account!, args.Amount, changedBy, args.Actor);
            error = ToError(result);
        }

        UpdateUi(ent, error);
    }

    private static LocId? ToError(PersonalBankResult result)
    {
        return result == PersonalBankResult.Success ? (LocId?) null : PersonalBankSystem.GetErrorLocId(result);
    }

    /// <summary>
    /// Checks that the card in the slot may change the given account.
    /// </summary>
    /// <returns>Why the change is refused, or null if it is allowed.</returns>
    private LocId? TryGetTarget(Entity<AccountingConsoleComponent> ent,
        int number,
        out Entity<PersonalBankComponent> station,
        out PersonalBankAccount? account,
        out string changedBy)
    {
        station = default;
        account = null;
        changedBy = string.Empty;

        if (ent.Comp.AdminSignature is { } signature)
        {
            if (!TryGetStationAccount(ent, number, out station, out account))
                return "accounting-console-error-no-account";

            changedBy = Loc.GetString(signature);
            return null;
        }

        if (ent.Comp.IdSlot.Item is not { } card || !_accessReader.IsAllowed(card, ent))
            return "accounting-console-error-access";

        if (!TryGetStationAccount(ent, number, out station, out account))
            return "accounting-console-error-no-account";

        if (_bank.TryGetCardAccount(card, out _, out var own) && own.Number == number)
            return "accounting-console-error-own";

        changedBy = GetCardName(card);
        return null;
    }

    /// <summary>
    /// Finds an account of the console's own station. Accounts of other stations stay hidden,
    /// except on an admin console, which finds any account.
    /// </summary>
    private bool TryGetStationAccount(Entity<AccountingConsoleComponent> console,
        int number,
        out Entity<PersonalBankComponent> station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = default;
        if (!_bank.TryGetAccount(number, out var accountStation, out account)
            || console.Comp.AdminSignature == null && accountStation.Value.Owner != _station.GetOwningStation(console))
        {
            account = null;
            return false;
        }

        station = accountStation.Value;
        return true;
    }

    private string GetCardName(EntityUid card)
    {
        return _idCard.TryGetIdCard(card, out var id) && id.Value.Comp.FullName is { } name
            ? name
            : Name(card);
    }

    private void UpdateUi(Entity<AccountingConsoleComponent> ent, LocId? error)
    {
        var admin = ent.Comp.AdminSignature;
        var card = admin == null ? ent.Comp.IdSlot.Item : null;
        var authorized = admin != null || card != null && _accessReader.IsAllowed(card.Value, ent);
        var cardName = admin != null ? Loc.GetString(admin.Value) : card == null ? null : GetCardName(card.Value);
        var state = new AccountingConsoleUiState(authorized, cardName)
        {
            Card = GetNetEntity(card),
            CardJob = admin != null
                ? Loc.GetString("accounting-console-full-access")
                : card != null && _idCard.TryGetIdCard(card.Value, out var id) ? id.Value.Comp.LocalizedJobTitle ?? string.Empty : string.Empty,
            NoCard = admin != null,
            Error = error,
            MinMultiplier = ent.Comp.MinMultiplier,
            MaxMultiplier = ent.Comp.MaxMultiplier,
            MultiplierStep = ent.Comp.MultiplierStep,
        };

        // Without access the console shows nothing about the accounts.
        // An admin console lists every station, a normal one only its own.
        var station = admin == null ? _station.GetOwningStation(ent) : null;
        if (authorized && (admin != null || station != null))
        {
            int? own = card != null && _bank.TryGetCardAccount(card.Value, out _, out var ownAccount) ? ownAccount.Number : null;

            state.Accounts = _bank.GetAllAccounts()
                .Where(a => admin != null || a.Station.Owner == station)
                .Select(a => ToEntry(a.Account, own))
                .OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (ent.Comp.SelectedAccount is { } selected && TryGetStationAccount(ent, selected, out _, out var selectedAccount))
            {
                state.Selected = selected;
                state.History = new(selectedAccount.History);
                state.History.Reverse();
            }
        }

        _ui.SetUiState(ent.Owner, AccountingConsoleUiKey.Key, state);
    }

    private AccountingConsoleAccount ToEntry(PersonalBankAccount account, int? own)
    {
        var salary = _bank.GetSalary(account);
        var job = _bank.GetJob(account) is { } jobId && _proto.TryIndex(jobId, out var jobProto)
            ? jobProto.LocalizedName
            : string.Empty;

        return new AccountingConsoleAccount
        {
            Number = account.Number,
            Name = account.OwnerName,
            Job = job,
            Balance = account.Balance,
            Salary = salary.Amount,
            BaseSalary = _bank.GetUnroundedBaseSalary(account),
            Multiplier = account.SalaryMultiplier,
            Frozen = account.Frozen,
            AdvanceOwed = account.AdvanceOwed,
            CentralCommandPaid = salary is { Amount: > 0, Account: null },
            Own = account.Number == own,
        };
    }
}
