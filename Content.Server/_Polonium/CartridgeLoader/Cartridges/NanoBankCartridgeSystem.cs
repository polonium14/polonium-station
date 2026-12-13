using System.Diagnostics.CodeAnalysis;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared.Access.Systems;
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// Handles the NanoBank PDA program. All checks of the account happen in <see cref="PersonalBankSystem"/>;
/// this system finds the account behind the ID card in the PDA, keeps the session opened with its PIN
/// and reports the result.
/// </summary>
public sealed partial class NanoBankCartridgeSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private ContractBoardSystem _contracts = default!;
    [Dependency] private FineSystem _fines = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PaydaySystem _payday = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private PrivateOrderSystem _orders = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NanoBankCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<NanoBankCartridgeComponent, CartridgeMessageEvent>(OnUiMessage);
        SubscribeLocalEvent<NanoBankCartridgeComponent, CartridgeDeactivatedEvent>(OnDeactivated);
        SubscribeLocalEvent<CartridgeLoaderComponent, BoundUIClosedEvent>(OnLoaderUiClosed);
        SubscribeLocalEvent<PersonalBankAccountsChangedEvent>(OnAccountsChanged);
        SubscribeLocalEvent<PersonalBankPinResetEvent>(OnPinReset);
        SubscribeLocalEvent<PersonalBankTransactionAddedEvent>(OnTransactionAdded);
        SubscribeLocalEvent<ContractBoardChangedEvent>(OnContractsChanged);
    }

    /// <summary>
    /// Rings the PDA that holds the account's ID card when money comes in, like a message does.
    /// </summary>
    private void OnTransactionAdded(ref PersonalBankTransactionAddedEvent args)
    {
        var transaction = args.Transaction;
        if (transaction.Amount <= 0
            || args.Account.Card is not { } card
            || !_container.TryGetContainingContainer((card, null, null), out var container)
            || !TryComp<PdaComponent>(container.Owner, out var pda)
            || pda.ContainedId != card)
            return;

        var loader = container.Owner;
        if (_cartridgeLoader.TryGetProgram<NanoBankCartridgeComponent>(loader) is not { } program
            || !program.Comp.IncomeNotifications.TryGetValue(transaction.Kind, out var message))
            return;

        _cartridgeLoader.SendNotification(loader,
            Loc.GetString(Comp<CartridgeComponent>(program).ProgramName),
            Loc.GetString(message,
                ("amount", transaction.Amount),
                ("counterparty", transaction.Counterparty ?? string.Empty),
                ("percent", transaction.Percent)));
    }

    private void OnUiReady(Entity<NanoBankCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        UpdateUiState(ent, args.Loader);
    }

    private void OnUiMessage(EntityUid uid, NanoBankCartridgeComponent component, CartridgeMessageEvent args)
    {
        Entity<NanoBankCartridgeComponent> ent = (uid, component);
        var loader = GetEntity(args.LoaderUid);
        var user = args.Actor;

        if (args is NanoBankLoginMessage login)
        {
            // Strings from the network can be null.
            Login(ent, loader, login.Pin ?? string.Empty, user);
            UpdateUiState(ent, loader);
            return;
        }

        if (args is not (NanoBankLookupMessage or NanoBankTransferMessage or NanoBankOrderMessage or NanoBankPayFineMessage
            or NanoBankContractPostMessage or NanoBankContractActionMessage))
            return;

        // The client may still send an action from a session that just ended.
        if (!TryGetSessionAccount(ent, loader, out var station, out var account))
        {
            UpdateUiState(ent, loader);
            return;
        }

        switch (args)
        {
            case NanoBankLookupMessage lookup:
                component.RecipientNumber = lookup.AccountNumber;
                component.Error = null;
                break;

            case NanoBankTransferMessage transfer:
                var result = _bank.TryTransferUnlocked(station.Value, account, transfer.AccountNumber, transfer.Amount, user);
                Report(component, result, loader, user, "nanobank-popup-transferred", ("amount", transfer.Amount));
                break;

            case NanoBankOrderMessage order:
                component.Error = _orders.TryOrder(station.Value, account, order.Product, order.Reason ?? string.Empty, user);
                if (component.Error == null && _proto.TryIndex(order.Product, out var product))
                    _popup.PopupEntity(Loc.GetString("nanobank-popup-ordered", ("product", product.Name)), loader, user);
                break;

            case NanoBankPayFineMessage payFine:
                component.Error = _fines.TryPayUnlocked(station.Value, account, payFine.FineId, user);
                if (component.Error == null)
                    _popup.PopupEntity(Loc.GetString("nanobank-popup-fine-paid"), loader, user);
                break;

            // Strings from the network can be null.
            case NanoBankContractPostMessage post:
                component.Error = _contracts.TryPost(station.Value, account, post.Title ?? string.Empty, post.Description ?? string.Empty, post.Reward, user);
                if (component.Error == null)
                    _popup.PopupEntity(Loc.GetString("nanobank-popup-contract-posted"), loader, user);
                break;

            case NanoBankContractActionMessage contract:
                component.Error = _contracts.TryAct(station.Value, account, contract.Contract, contract.Revision, contract.Action, IsArbiter(ent, loader), user);
                break;
        }

        UpdateUiState(ent, loader);
    }

    /// <summary>
    /// Opens a session for the ID card in the PDA if the PIN is right. Wrong PINs count towards the same
    /// lockout as everywhere else.
    /// </summary>
    private void Login(Entity<NanoBankCartridgeComponent> ent, EntityUid loader, string pin, EntityUid user)
    {
        if (!TryComp<PdaComponent>(loader, out var pda)
            || pda.ContainedId is not { } card
            || !_bank.TryGetCardAccount(card, out var station, out var account))
            return;

        var result = _bank.TryUsePin(station.Value, account, pin, user);
        if (result != PersonalBankResult.Success)
        {
            ent.Comp.Error = PersonalBankSystem.GetErrorLocId(result);
            return;
        }

        ent.Comp.Error = null;
        ent.Comp.SessionCard = card;
    }

    private void Logout(Entity<NanoBankCartridgeComponent> ent)
    {
        ent.Comp.SessionCard = null;
        ent.Comp.RecipientNumber = null;
        ent.Comp.Error = null;
    }

    /// <summary>
    /// Leaving the program for another one or for the PDA's home screen ends the session.
    /// </summary>
    private void OnDeactivated(Entity<NanoBankCartridgeComponent> ent, ref CartridgeDeactivatedEvent args)
    {
        Logout(ent);
    }

    /// <summary>
    /// Closing the PDA ends the session, even though the program stays active for the next time it opens.
    /// </summary>
    private void OnLoaderUiClosed(Entity<CartridgeLoaderComponent> ent, ref BoundUIClosedEvent args)
    {
        if (!args.UiKey.Equals(ent.Comp.UiKey))
            return;

        if (_cartridgeLoader.TryGetProgram<NanoBankCartridgeComponent>(ent.AsNullable()) is { } program)
            Logout(program);
    }

    /// <summary>
    /// A new PIN ends the sessions opened with the old one.
    /// </summary>
    private void OnPinReset(ref PersonalBankPinResetEvent args)
    {
        var query = EntityQueryEnumerator<NanoBankCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var app, out var cartridge))
        {
            if (app.SessionCard is not { } card
                || !_bank.TryGetCardAccount(card, out _, out var account)
                || account.Number != args.AccountNumber)
                continue;

            Logout((uid, app));
            if (cartridge.LoaderUid is { } loader && IsOpen(uid, loader))
                UpdateUiState((uid, app), loader);
        }
    }

    /// <summary>
    /// Confirms a success with a popup. A failure is shown inside the program instead, until the next action.
    /// </summary>
    private void Report(NanoBankCartridgeComponent component,
        PersonalBankResult result,
        EntityUid loader,
        EntityUid user,
        string successMessage,
        params (string, object)[] args)
    {
        component.Error = result == PersonalBankResult.Success ? (LocId?) null : PersonalBankSystem.GetErrorLocId(result);

        if (result == PersonalBankResult.Success)
            _popup.PopupEntity(Loc.GetString(successMessage, args), loader, user);
    }

    private void OnContractsChanged(ref ContractBoardChangedEvent args)
    {
        var query = EntityQueryEnumerator<NanoBankCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var app, out var cartridge))
        {
            if (app.SessionCard is not { } card
                || cartridge.LoaderUid is not { } loader
                || !IsOpen(uid, loader)
                || !_bank.TryGetCardAccount(card, out var station, out _)
                || station.Value.Owner != args.Station)
                continue;

            UpdateUiState((uid, app), loader);
        }
    }

    /// <summary>
    /// Whether the ID card in the PDA can settle disputes over contracts.
    /// </summary>
    private bool IsArbiter(Entity<NanoBankCartridgeComponent> ent, EntityUid loader)
    {
        if (CompOrNull<PdaComponent>(loader)?.ContainedId is not { } card)
            return false;

        var tags = _accessReader.FindAccessTags(card, new HashSet<EntityUid> { card });
        foreach (var access in ent.Comp.ArbiterAccess)
        {
            if (tags.Contains(access))
                return true;
        }

        return false;
    }

    private void OnAccountsChanged(ref PersonalBankAccountsChangedEvent args)
    {
        var query = EntityQueryEnumerator<NanoBankCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var app, out var cartridge))
        {
            if (cartridge.LoaderUid is not { } loader
                || !IsOpen(uid, loader)
                || !TryComp<PdaComponent>(loader, out var pda)
                || pda.ContainedId is not { } card
                || !_bank.TryGetCardAccount(card, out _, out var account)
                || !args.Accounts.Contains(account.Number))
                continue;

            UpdateUiState((uid, app), loader);
        }
    }

    /// <summary>
    /// Refreshes the open program when the ID card in the PDA changes. Inserting or removing the card
    /// raises nothing the program receives, so it is polled.
    /// </summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<NanoBankCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var app, out var cartridge))
        {
            if (curTime < app.NextUpdate)
                continue;

            app.NextUpdate = curTime + app.UpdateInterval;

            if (cartridge.LoaderUid is not { } loader
                || !IsOpen(uid, loader)
                || !TryComp<PdaComponent>(loader, out var pda)
                || pda.ContainedId == app.LastCard)
                continue;

            UpdateUiState((uid, app), loader);
        }
    }

    private bool IsOpen(EntityUid program, EntityUid loader)
    {
        return TryComp<CartridgeLoaderComponent>(loader, out var loaderComp)
               && loaderComp.ActiveProgram == program
               && _ui.IsUiOpen(loader, loaderComp.UiKey);
    }

    /// <summary>
    /// The account of the session, if the ID card whose PIN was entered is still in the PDA.
    /// </summary>
    private bool TryGetSessionAccount(Entity<NanoBankCartridgeComponent> ent,
        EntityUid loader,
        [NotNullWhen(true)] out Entity<PersonalBankComponent>? station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = null;
        account = null;

        return TryComp<PdaComponent>(loader, out var pda)
               && pda.ContainedId is { } card
               && card == ent.Comp.SessionCard
               && _bank.TryGetCardAccount(card, out station, out account);
    }

    private void UpdateUiState(Entity<NanoBankCartridgeComponent> ent, EntityUid loader)
    {
        var card = CompOrNull<PdaComponent>(loader)?.ContainedId;
        if (card != ent.Comp.LastCard)
            ent.Comp.Error = null;

        ent.Comp.LastCard = card;

        // Taking the card out or putting in another one ends the session.
        if (ent.Comp.SessionCard != null && card != ent.Comp.SessionCard)
            Logout(ent);

        NanoBankUiState state;
        if (card == null)
        {
            state = new NanoBankUiState(NanoBankStatus.NoCard);
        }
        else if (!_bank.TryGetCardAccount(card.Value, out var station, out var account))
        {
            state = new NanoBankUiState(NanoBankStatus.NoAccount);
        }
        else if (ent.Comp.SessionCard == null)
        {
            state = new NanoBankUiState(NanoBankStatus.Login)
            {
                AccountNumber = account.Number,
                OwnerName = account.OwnerName,
                Balance = account.Balance,
                LockedUntil = _bank.IsLocked(account) ? _payday.ToRoundTime(account.LockedUntil) : null,
                PinAttemptsLeft = station.Value.Comp.MaxPinAttempts - account.FailedPinAttempts,
                Frozen = account.Frozen,
            };
        }
        else
        {
            state = new NanoBankUiState(NanoBankStatus.Account)
            {
                Station = GetNetEntity(station.Value),
                AccountNumber = account.Number,
                OwnerName = account.OwnerName,
                Balance = account.Balance,
                Salary = _bank.GetSalary(account).Amount,
                NextPayday = _payday.GetNextPayday(station.Value),
                LockedUntil = _bank.IsLocked(account) ? _payday.ToRoundTime(account.LockedUntil) : null,
                Frozen = account.Frozen,
                Fines = _fines.GetFines(null, account.Number),
                AdvanceOwed = account.AdvanceOwed,
                History = new(account.History),
                RecipientNumber = ent.Comp.RecipientNumber,
            };
            state.History.Reverse();
            FillContracts(state, ent, loader, station.Value, account);

            if (ent.Comp.RecipientNumber is { } recipient && _bank.TryGetAccount(recipient, out _, out var recipientAccount))
                state.RecipientName = recipientAccount.OwnerName;
        }

        state.Error = ent.Comp.Error;
        _cartridgeLoader.UpdateCartridgeUiState(loader, state);
    }

    private void FillContracts(NanoBankUiState state,
        Entity<NanoBankCartridgeComponent> ent,
        EntityUid loader,
        Entity<PersonalBankComponent> station,
        PersonalBankAccount account)
    {
        state.Arbiter = IsArbiter(ent, loader);
        state.ContractMinReward = _contracts.MinReward;

        var contracts = _contracts.GetContracts(station);
        for (var i = contracts.Count - 1; i >= 0; i--)
        {
            state.Contracts.Add(_contracts.ToEntry(contracts[i], account.Number));
        }
    }
}
