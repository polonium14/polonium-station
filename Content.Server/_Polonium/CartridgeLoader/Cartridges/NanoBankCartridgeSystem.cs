using System.Diagnostics.CodeAnalysis;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared.Cargo.Components;
using Content.Shared.CartridgeLoader;
using Content.Shared.Interaction;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// Handles the NanoBank PDA program. All checks happen in <see cref="PersonalBankSystem"/>,
/// this system only finds the account behind the ID card in the PDA and reports the result.
/// </summary>
public sealed partial class NanoBankCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private FineSystem _fines = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PaydaySystem _payday = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private PrivateOrderSystem _orders = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NanoBankCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<NanoBankCartridgeComponent, CartridgeMessageEvent>(OnUiMessage);
        SubscribeLocalEvent<NanoBankCartridgeComponent, CartridgeRelayedEvent<InteractUsingEvent>>(OnInteractUsing);
        SubscribeLocalEvent<PersonalBankAccountChangedEvent>(OnAccountChanged);
    }

    private void OnUiReady(Entity<NanoBankCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        UpdateUiState(ent, args.Loader);
    }

    /// <summary>
    /// Cash used on the PDA goes into the account of the ID card inside.
    /// </summary>
    private void OnInteractUsing(Entity<NanoBankCartridgeComponent> ent, ref CartridgeRelayedEvent<InteractUsingEvent> args)
    {
        var interact = args.Args;
        if (interact.Handled || !HasComp<CashComponent>(interact.Used))
            return;

        interact.Handled = true;
        var loader = args.Loader.Owner;

        if (!TryGetAccount(loader, out var station, out var account))
        {
            _popup.PopupEntity(Loc.GetString("nanobank-popup-no-account"), loader, interact.User);
            return;
        }

        var amount = _bank.TryDeposit(station.Value, account, interact.Used, interact.User);
        _popup.PopupEntity(amount > 0
                ? Loc.GetString("nanobank-popup-deposited", ("amount", amount))
                : Loc.GetString("nanobank-popup-deposit-refused"),
            loader,
            interact.User);
    }

    private void OnUiMessage(EntityUid uid, NanoBankCartridgeComponent component, CartridgeMessageEvent args)
    {
        Entity<NanoBankCartridgeComponent> ent = (uid, component);
        var loader = GetEntity(args.LoaderUid);
        var user = args.Actor;

        switch (args)
        {
            case NanoBankLookupMessage lookup:
                component.RecipientNumber = lookup.AccountNumber;
                component.Error = null;
                break;

            case NanoBankTransferMessage transfer:
                if (TryGetAccount(loader, out var station, out var account))
                {
                    var result = _bank.TryTransfer(station.Value, account, transfer.AccountNumber, transfer.Amount, transfer.Pin, user);
                    Report(component, result, loader, user, "nanobank-popup-transferred", ("amount", transfer.Amount));
                }
                break;

            case NanoBankWithdrawMessage withdraw:
                if (TryGetAccount(loader, out station, out account))
                {
                    var result = _bank.TryWithdraw(station.Value, account, withdraw.Amount, withdraw.Pin, user);
                    Report(component, result, loader, user, "nanobank-popup-withdrawn", ("amount", withdraw.Amount));
                }
                break;

            case NanoBankOrderMessage order:
                if (TryGetAccount(loader, out station, out account))
                {
                    // Strings from the network can be null.
                    component.Error = _orders.TryOrder(station.Value, account, order.Product, order.Reason ?? string.Empty, order.Pin ?? string.Empty, user);
                    if (component.Error == null && _proto.TryIndex(order.Product, out var product))
                        _popup.PopupEntity(Loc.GetString("nanobank-popup-ordered", ("product", product.Name)), loader, user);
                }
                break;

            case NanoBankPayFineMessage payFine:
                if (TryGetAccount(loader, out station, out account))
                {
                    component.Error = _fines.TryPay(station.Value, account, payFine.FineId, payFine.Pin ?? string.Empty, user);
                    if (component.Error == null)
                        _popup.PopupEntity(Loc.GetString("nanobank-popup-fine-paid"), loader, user);
                }
                break;

            case NanoBankLinkMessage link:
                if (TryComp<PdaComponent>(loader, out var pda) && pda.ContainedId is { } card)
                {
                    var result = _bank.TryLinkCard(link.AccountNumber, link.Pin, card, user);
                    Report(component, result, loader, user, "nanobank-popup-linked");
                }
                break;

            default:
                return;
        }

        UpdateUiState(ent, loader);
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

    private void OnAccountChanged(ref PersonalBankAccountChangedEvent args)
    {
        var query = EntityQueryEnumerator<NanoBankCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var app, out var cartridge))
        {
            if (cartridge.LoaderUid is not { } loader
                || !IsOpen(uid, loader)
                || !TryComp<PdaComponent>(loader, out var pda)
                || pda.ContainedId is not { } card
                || !_bank.TryGetCardAccount(card, out _, out var account)
                || account.Number != args.AccountNumber)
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

    private bool TryGetAccount(EntityUid loader,
        [NotNullWhen(true)] out Entity<PersonalBankComponent>? station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = null;
        account = null;

        return TryComp<PdaComponent>(loader, out var pda)
               && pda.ContainedId is { } card
               && _bank.TryGetCardAccount(card, out station, out account);
    }

    private void UpdateUiState(Entity<NanoBankCartridgeComponent> ent, EntityUid loader)
    {
        var card = CompOrNull<PdaComponent>(loader)?.ContainedId;
        if (card != ent.Comp.LastCard)
            ent.Comp.Error = null;

        ent.Comp.LastCard = card;

        NanoBankUiState state;
        if (card == null)
        {
            state = new NanoBankUiState(NanoBankStatus.NoCard);
        }
        else if (!_bank.TryGetCardAccount(card.Value, out var station, out var account))
        {
            state = new NanoBankUiState(NanoBankStatus.NoAccount);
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

            if (ent.Comp.RecipientNumber is { } recipient && _bank.TryGetAccount(recipient, out _, out var recipientAccount))
                state.RecipientName = recipientAccount.OwnerName;
        }

        state.Error = ent.Comp.Error;
        _cartridgeLoader.UpdateCartridgeUiState(loader, state);
    }
}
