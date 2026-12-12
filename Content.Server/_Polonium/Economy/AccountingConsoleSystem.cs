using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Station.Systems;
using Content.Shared.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// The accounting console: lists the personal accounts of its station and lets whoever has the console's access
/// on the inserted ID card change salaries and pay bonuses and advances.
/// A department head sees and manages only their department; the Head of Personnel and the Captain manage
/// everyone and can also freeze accounts. A department head can't change their own account.
/// An admin console needs no card and works with the accounts of every station.
/// On a request console the accounts are a tab of its screen: the user's own ID decides there, only the console's
/// department is listed, and each user gets their own state. There the department's contracts can also be posted,
/// withdrawn and confirmed, paid from the department's account.
/// </summary>
public sealed partial class AccountingConsoleSystem : SharedAccountingConsoleSystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private ContractBoardSystem _contracts = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AccountingConsoleComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<AccountingConsoleComponent, BoundUIClosedEvent>(OnUiClosed);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleRefreshMessage>(OnRefresh);
        SubscribeLocalEvent<AccountingConsoleComponent, EntInsertedIntoContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AccountingConsoleComponent, EntRemovedFromContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleSelectMessage>(OnSelect);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleSetMultiplierMessage>(OnSetMultiplier);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleSetFrozenMessage>(OnSetFrozen);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleAdvanceMessage>(OnAdvance);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleBonusMessage>(OnBonus);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleContractPostMessage>(OnContractPost);
        SubscribeLocalEvent<AccountingConsoleComponent, AccountingConsoleContractActionMessage>(OnContractAction);
        SubscribeLocalEvent<PersonalBankAccountsChangedEvent>(OnAccountsChanged);
        SubscribeLocalEvent<BankBalanceUpdatedEvent>(OnDepartmentBalanceChanged);
        SubscribeLocalEvent<ContractBoardChangedEvent>(OnContractsChanged);
    }

    private void OnUiOpened(Entity<AccountingConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (ent.Comp.Department == null)
        {
            UpdateUi(ent, null);
            return;
        }

        // the wires panel opens on the same console
        if (IsMainUi(ent, args.UiKey))
            SendUserState(ent, args.Actor, null);
    }

    private void OnUiClosed(Entity<AccountingConsoleComponent> ent, ref BoundUIClosedEvent args)
    {
        if (ent.Comp.Department != null && IsMainUi(ent, args.UiKey))
            ent.Comp.SelectedByUser.Remove(args.Actor);
    }

    private void OnRefresh(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleRefreshMessage args)
    {
        if (ent.Comp.Department != null)
            SendUserState(ent, args.Actor, null);
    }

    /// <summary>
    /// Whether the key is the screen the console opens on activation, which shows the accounts tab.
    /// </summary>
    private bool IsMainUi(Entity<AccountingConsoleComponent> ent, Enum key)
    {
        return TryComp<ActivatableUIComponent>(ent, out var activatable) && Equals(activatable.Key, key);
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
            if (IsOpen((uid, console)))
                UpdateUi((uid, console), null);
        }
    }

    private bool IsOpen(Entity<AccountingConsoleComponent> ent)
    {
        if (ent.Comp.Department == null)
            return _ui.IsUiOpen(ent.Owner, AccountingConsoleUiKey.Key);

        return TryComp<ActivatableUIComponent>(ent, out var activatable)
               && activatable.Key != null
               && _ui.IsUiOpen(ent.Owner, activatable.Key);
    }

    /// <summary>
    /// The bonus limit follows the department's balance, so open consoles of the station show the new one.
    /// </summary>
    private void OnDepartmentBalanceChanged(ref BankBalanceUpdatedEvent args)
    {
        var query = EntityQueryEnumerator<AccountingConsoleComponent>();
        while (query.MoveNext(out var uid, out var console))
        {
            if (IsOpen((uid, console))
                && (console.AdminSignature != null || _station.GetOwningStation(uid) == args.Station))
                UpdateUi((uid, console), null);
        }
    }

    /// <summary>
    /// Open request consoles of the station show the department's contracts as they are taken and finished.
    /// </summary>
    private void OnContractsChanged(ref ContractBoardChangedEvent args)
    {
        var query = EntityQueryEnumerator<AccountingConsoleComponent>();
        while (query.MoveNext(out var uid, out var console))
        {
            if (console.Department != null
                && IsOpen((uid, console))
                && _station.GetOwningStation(uid) == args.Station)
                UpdateUi((uid, console), null);
        }
    }

    private void OnSelect(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleSelectMessage args)
    {
        LocId? error = null;
        if (TryGetStationAccount(ent, args.Account, out _, out var account)
            && TryGetScope(ent, args.Actor, out var scope, out _)
            && IsVisible(scope, account))
        {
            if (ent.Comp.Department != null)
                ent.Comp.SelectedByUser[args.Actor] = args.Account;
            else
                ent.Comp.SelectedAccount = args.Account;
        }
        else
        {
            error = "accounting-console-error-no-account";
        }

        UpdateUi(ent, error, args.Actor);
    }

    private void OnSetMultiplier(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleSetMultiplierMessage args)
    {
        // NaN gets through the clamp, because every comparison with it is false.
        if (!float.IsFinite(args.Multiplier))
        {
            Log.Info($"{ToPrettyString(args.Actor)} sent salary multiplier {args.Multiplier} to {ToPrettyString(ent)}, ignored");
            return;
        }

        var error = TryGetTarget(ent, args.Actor, args.Account, out var station, out var account, out var changedBy, out var scope, out var canFreeze);
        if (error == null && !CanManageSalary(ent, scope, account!))
            error = "accounting-console-error-department";

        if (error == null)
        {
            var result = _bank.TrySetSalaryMultiplier(station, account!, ClampMultiplier(ent.Comp, args.Multiplier), changedBy, args.Actor);
            error = ToError(result);
        }

        UpdateUi(ent, error, args.Actor);
    }

    private void OnSetFrozen(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleSetFrozenMessage args)
    {
        var error = TryGetTarget(ent, args.Actor, args.Account, out var station, out var account, out var changedBy, out var scope, out var canFreeze);
        // Freezing stops every payment, so it stays with whoever manages the whole crew.
        if (error == null && !canFreeze)
            error = "accounting-console-error-full-access";

        if (error == null)
            _bank.SetFrozen(station, account!, args.Frozen, changedBy, args.Actor);

        UpdateUi(ent, error, args.Actor);
    }

    private void OnAdvance(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleAdvanceMessage args)
    {
        var error = TryGetTarget(ent, args.Actor, args.Account, out var station, out var account, out var changedBy, out var scope, out var canFreeze);
        if (error == null && !CanManageSalary(ent, scope, account!))
            error = "accounting-console-error-department";

        if (error == null)
        {
            var result = _bank.TryGiveAdvance(station, account!, args.Amount, changedBy, args.Actor);
            error = ToError(result);
        }

        UpdateUi(ent, error, args.Actor);
    }

    private void OnBonus(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleBonusMessage args)
    {
        var error = TryGetTarget(ent, args.Actor, args.Account, out var station, out var account, out var changedBy, out var scope, out var canFreeze);
        if (error == null)
        {
            if (GetBonusDepartment(scope, account!) is { } department)
                error = ToError(_bank.TryGiveBonus(station, account!, department, args.Amount, changedBy, args.Actor));
            else
                error = "accounting-console-error-department";
        }

        UpdateUi(ent, error, args.Actor);
    }

    private void OnContractPost(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleContractPostMessage args)
    {
        var error = TryGetDepartment(ent, args.Actor, out var station, out var department, out var holder);
        if (error == null)
        {
            // Strings from the network can be null.
            error = _contracts.TryPostForDepartment(station,
                department,
                args.Title ?? string.Empty,
                args.Description ?? string.Empty,
                args.Reward,
                GetHolderName(ent, holder),
                args.Actor);
        }

        if (error == null)
            _popup.PopupEntity(Loc.GetString("nanobank-popup-contract-posted"), ent, args.Actor);

        UpdateUi(ent, error, args.Actor);
    }

    private void OnContractAction(Entity<AccountingConsoleComponent> ent, ref AccountingConsoleContractActionMessage args)
    {
        var error = TryGetDepartment(ent, args.Actor, out var station, out var department, out var holder);
        if (error == null)
        {
            error = _contracts.TryActForDepartment(station,
                department,
                args.Contract,
                args.Revision,
                args.Action,
                GetOwnAccounts(ent, holder),
                args.Actor);
        }

        UpdateUi(ent, error, args.Actor);
    }

    /// <summary>
    /// Checks that the user manages the department of this request console, whose contracts they want to change.
    /// </summary>
    /// <returns>Why it is refused, or null if it is allowed.</returns>
    private LocId? TryGetDepartment(Entity<AccountingConsoleComponent> ent,
        EntityUid user,
        out Entity<PersonalBankComponent> station,
        out ProtoId<CargoAccountPrototype> department,
        out EntityUid holder)
    {
        station = default;
        department = default;
        holder = default;

        if (ent.Comp.Department is not { } consoleDepartment
            || !TryGetScope(ent, user, out var scope, out _)
            || !InScope(scope, consoleDepartment)
            || GetAccessHolder(ent, user) is not { } accessHolder)
            return "accounting-console-error-access";

        if (_station.GetOwningStation(ent) is not { } owning || !TryComp<PersonalBankComponent>(owning, out var bank))
            return "accounting-console-error-no-account";

        station = (owning, bank);
        department = consoleDepartment;
        holder = accessHolder;
        return null;
    }

    private static bool InScope(HashSet<ProtoId<CargoAccountPrototype>>? scope, ProtoId<CargoAccountPrototype>? department)
    {
        return scope == null || department is { } id && scope.Contains(id);
    }

    /// <summary>
    /// Whether the console shows the account: everyone with full access, otherwise the people of the managed
    /// departments.
    /// </summary>
    private bool IsVisible(HashSet<ProtoId<CargoAccountPrototype>>? scope, PersonalBankAccount account)
    {
        return scope == null || _bank.GetDepartment(account) is { } department && scope.Contains(department);
    }

    /// <summary>
    /// The department that pays a bonus given from this console: the one that pays the owner's salary, if the card
    /// manages it.
    /// </summary>
    private ProtoId<CargoAccountPrototype>? GetBonusDepartment(HashSet<ProtoId<CargoAccountPrototype>>? scope, PersonalBankAccount account)
    {
        var department = _bank.GetDepartment(account);
        return department != null && InScope(scope, department) ? department : null;
    }

    /// <summary>
    /// Whether the console may change the owner's salary or give an advance: only the managed departments pay
    /// from their budget. Central Command sets the salaries it pays itself, such as the Captain's, so only an
    /// admin console changes them.
    /// </summary>
    private bool CanManageSalary(Entity<AccountingConsoleComponent> ent,
        HashSet<ProtoId<CargoAccountPrototype>>? scope,
        PersonalBankAccount account)
    {
        if (ent.Comp.AdminSignature != null)
            return true;

        return _bank.GetDepartment(account) is { } department && InScope(scope, department);
    }

    private static LocId? ToError(PersonalBankResult result)
    {
        return result == PersonalBankResult.Success ? (LocId?) null : PersonalBankSystem.GetErrorLocId(result);
    }

    /// <summary>
    /// Checks that the user, or the card in the slot, may change the given account.
    /// </summary>
    /// <returns>Why the change is refused, or null if it is allowed.</returns>
    private LocId? TryGetTarget(Entity<AccountingConsoleComponent> ent,
        EntityUid user,
        int number,
        out Entity<PersonalBankComponent> station,
        out PersonalBankAccount? account,
        out string changedBy,
        out HashSet<ProtoId<CargoAccountPrototype>>? scope,
        out bool canFreeze)
    {
        station = default;
        account = null;
        changedBy = string.Empty;

        if (!TryGetScope(ent, user, out scope, out canFreeze))
            return "accounting-console-error-access";

        if (ent.Comp.AdminSignature is { } signature)
        {
            if (!TryGetStationAccount(ent, number, out station, out account))
                return "accounting-console-error-no-account";

            changedBy = Loc.GetString(signature);
            return null;
        }

        if (GetAccessHolder(ent, user) is not { } holder)
            return "accounting-console-error-access";

        if (!TryGetStationAccount(ent, number, out station, out account) || !IsVisible(scope, account))
            return "accounting-console-error-no-account";

        // Whoever manages the whole crew changes their own account too: the Head of Personnel is paid by Service.
        // The Captain's salary stays fixed anyway, because Central Command pays it.
        if (!canFreeze && GetOwnAccounts(ent, holder).Contains(number))
            return "accounting-console-error-own";

        changedBy = GetHolderName(ent, holder);
        return null;
    }

    /// <summary>
    /// The ID card that names whoever makes the changes: the one in the slot, or the one the user carries.
    /// </summary>
    private EntityUid? GetIdCard(Entity<AccountingConsoleComponent> ent, EntityUid holder)
    {
        if (ent.Comp.Department == null)
            return holder;

        return _idCard.TryFindIdCard(holder, out var id) ? id.Owner : null;
    }

    /// <summary>
    /// Accounts of the card in the slot, or of every ID card the user carries, because any of them can give
    /// the access. A department head can't change them.
    /// </summary>
    private HashSet<int> GetOwnAccounts(Entity<AccountingConsoleComponent> ent, EntityUid holder)
    {
        var own = new HashSet<int>();
        var items = ent.Comp.Department == null
            ? new HashSet<EntityUid> { holder }
            : _accessReader.FindPotentialAccessItems(holder);

        foreach (var item in items)
        {
            if (_idCard.TryGetIdCard(item, out var card) && _bank.TryGetCardAccount(card, out _, out var account))
                own.Add(account.Number);
        }

        return own;
    }

    private string GetHolderName(Entity<AccountingConsoleComponent> ent, EntityUid holder)
    {
        // the station AI carries no card
        return GetIdCard(ent, holder) is { } card ? GetCardName(card) : Name(holder);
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
        return _idCard.TryGetIdCard(card, out var id) && id.Comp.FullName is { } name
            ? name
            : Name(card);
    }

    /// <summary>
    /// Sends the accounts to whoever has them open.
    /// </summary>
    /// <param name="error">Why the last action failed. Only its author sees it on a request console.</param>
    /// <param name="actor">Who did the last action.</param>
    private void UpdateUi(Entity<AccountingConsoleComponent> ent, LocId? error, EntityUid? actor = null)
    {
        if (ent.Comp.Department == null)
        {
            _ui.SetUiState(ent.Owner, AccountingConsoleUiKey.Key, BuildState(ent, null, error));
            return;
        }

        if (!TryComp<ActivatableUIComponent>(ent, out var activatable) || activatable.Key is not { } key)
            return;

        foreach (var user in _ui.GetActors(ent.Owner, key).ToList())
        {
            SendUserState(ent, user, user == actor ? error : null);
        }
    }

    private void SendUserState(Entity<AccountingConsoleComponent> ent, EntityUid user, LocId? error)
    {
        if (!TryComp<ActivatableUIComponent>(ent, out var activatable) || activatable.Key is not { } key)
            return;

        _ui.ServerSendUiMessage(ent.Owner, key, new AccountingConsoleStateMessage(BuildState(ent, user, error)), user);
    }

    private AccountingConsoleUiState BuildState(Entity<AccountingConsoleComponent> ent, EntityUid? user, LocId? error)
    {
        var admin = ent.Comp.AdminSignature;
        var holder = GetAccessHolder(ent, user);
        var card = holder is { } h ? GetIdCard(ent, h) : null;
        var authorized = TryGetScope(ent, user, out var scope, out var canFreeze);
        var holderName = admin != null ? Loc.GetString(admin.Value) : holder == null ? null : GetHolderName(ent, holder.Value);
        var state = new AccountingConsoleUiState(authorized, holderName)
        {
            Card = GetNetEntity(card),
            CardJob = admin != null
                ? Loc.GetString("accounting-console-full-access")
                : card != null && _idCard.TryGetIdCard(card.Value, out var id) ? id.Comp.LocalizedJobTitle ?? string.Empty : string.Empty,
            // nothing to take out on an admin console or a request console
            NoCard = admin != null || ent.Comp.Department != null,
            Error = error,
            MinMultiplier = ent.Comp.MinMultiplier,
            MaxMultiplier = ent.Comp.MaxMultiplier,
            MultiplierStep = ent.Comp.MultiplierStep,
            FullAccess = scope == null,
            CanFreeze = canFreeze,
            Departments = scope == null ? string.Empty : string.Join(", ", scope.Select(_bank.DepartmentName)),
        };

        // Without access the console shows nothing about the accounts.
        // An admin console lists every station, a normal one only its own.
        var station = admin == null ? _station.GetOwningStation(ent) : null;
        if (!authorized || admin == null && station == null)
            return state;

        var own = holder is { } ownHolder && !canFreeze ? GetOwnAccounts(ent, ownHolder) : null;

        state.Accounts = _bank.GetAllAccounts()
            .Where(a => (admin != null || a.Station.Owner == station) && IsVisible(scope, a.Account))
            .Select(a => ToEntry(ent, a.Station, a.Account, own, scope))
            .OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        int? selected = ent.Comp.Department == null
            ? ent.Comp.SelectedAccount
            : user is { } u && ent.Comp.SelectedByUser.TryGetValue(u, out var bySelected) ? bySelected : null;

        if (selected is { } number
            && TryGetStationAccount(ent, number, out _, out var selectedAccount)
            && IsVisible(scope, selectedAccount))
        {
            state.Selected = number;
            state.History = new(selectedAccount.History);
            state.History.Reverse();
        }

        if (ent.Comp.Department is { } department
            && InScope(scope, department)
            && holder != null
            && TryComp<PersonalBankComponent>(station, out var stationBank))
        {
            // Every card counts here, even for full access: nobody confirms a payment to themselves.
            FillContracts(state, (station.Value, stationBank), department, GetOwnAccounts(ent, holder.Value));
        }

        return state;
    }

    private void FillContracts(AccountingConsoleUiState state,
        Entity<PersonalBankComponent> station,
        ProtoId<CargoAccountPrototype> department,
        HashSet<int> own)
    {
        state.DepartmentLimit = _bank.GetBonusLimit(station, department);
        state.ContractMinReward = _contracts.MinReward;
        state.ContractFee = _contracts.Fee;

        var contracts = _contracts.GetContracts(station);
        for (var i = contracts.Count - 1; i >= 0; i--)
        {
            if (contracts[i].PosterDepartment != department)
                continue;

            var entry = _contracts.ToEntry(contracts[i], null);
            entry.TakenByMe = contracts[i].TakerAccount is { } taker && own.Contains(taker);
            state.Contracts.Add(entry);
        }
    }

    private AccountingConsoleAccount ToEntry(Entity<AccountingConsoleComponent> ent,
        Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        HashSet<int>? own,
        HashSet<ProtoId<CargoAccountPrototype>>? scope)
    {
        var bonusDepartment = GetBonusDepartment(scope, account);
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
            Own = own != null && own.Contains(account.Number),
            CanManageSalary = CanManageSalary(ent, scope, account),
            BonusDepartment = bonusDepartment is { } bonus ? _bank.DepartmentName(bonus) : null,
            BonusLimit = bonusDepartment is { } limited ? _bank.GetBonusLimit(station, limited) : 0,
        };
    }
}
