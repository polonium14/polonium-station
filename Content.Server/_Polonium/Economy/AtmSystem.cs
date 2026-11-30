using System.Diagnostics.CodeAnalysis;
using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Destructible;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Repairable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// The ATM: withdraws and deposits cash, links accounts to new cards and pays fines. The card in the slot picks
/// the account; its PIN unlocks the ATM until the card comes out. A card that opens an account stays locked
/// in the slot until someone enters its PIN again, so a forgotten card can't be stolen. All checks of the
/// account itself happen in <see cref="PersonalBankSystem"/> and <see cref="FineSystem"/>.
/// </summary>
public sealed partial class AtmSystem : SharedAtmSystem
{
    [Dependency] private FineSystem _fines = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AtmComponent, BoundUIOpenedEvent>(OnUiOpened);
        SubscribeLocalEvent<AtmComponent, EntInsertedIntoContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AtmComponent, EntRemovedFromContainerMessage>(OnCardChanged);
        SubscribeLocalEvent<AtmComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<AtmComponent, BreakageEventArgs>(OnBreakage);
        SubscribeLocalEvent<AtmComponent, RepairedEvent>(OnRepaired);
        SubscribeLocalEvent<AtmComponent, AtmUnlockMessage>(OnUnlock);
        SubscribeLocalEvent<AtmComponent, AtmWithdrawMessage>(OnWithdraw);
        SubscribeLocalEvent<AtmComponent, AtmLinkMessage>(OnLink);
        SubscribeLocalEvent<AtmComponent, AtmEjectMessage>(OnEject);
        SubscribeLocalEvent<AtmComponent, AtmPayFineMessage>(OnPayFine);
        SubscribeLocalEvent<PersonalBankAccountChangedEvent>(OnAccountChanged);
        SubscribeLocalEvent<FinesChangedEvent>(OnFinesChanged);
    }

    private void OnUiOpened(Entity<AtmComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent, null);
    }

    /// <summary>
    /// Whatever goes in or comes out of the slot, the ATM locks again. A card with an account gets stuck
    /// in the slot until its PIN is entered.
    /// </summary>
    private void OnCardChanged<T>(Entity<AtmComponent> ent, ref T args) where T : ContainerModifiedMessage
    {
        if (args.Container.ID != AtmComponent.CardSlotId)
            return;

        ent.Comp.UnlockedCard = null;
        UpdateCardLock(ent);
        UpdateUi(ent, null);
    }

    private void UpdateCardLock(Entity<AtmComponent> ent)
    {
        _itemSlots.SetLock(ent.Owner, ent.Comp.CardSlot, TryGetAccount(ent, out _, out _));
    }

    /// <summary>
    /// Cash used on the ATM goes into the account of the card in the slot. Paying in needs no PIN.
    /// </summary>
    private void OnInteractUsing(Entity<AtmComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<CashComponent>(args.Used))
            return;

        args.Handled = true;

        if (!CanUse(ent))
        {
            _popup.PopupEntity(Loc.GetString("atm-popup-not-working"), ent, args.User);
            return;
        }

        if (!TryGetAccount(ent, out var station, out var account))
        {
            _popup.PopupEntity(Loc.GetString("atm-popup-no-account"), ent, args.User);
            return;
        }

        var amount = _bank.TryDeposit(station.Value, account, args.Used, args.User);
        if (amount > 0)
            _audio.PlayPvs(ent.Comp.CashSound, ent);

        _popup.PopupEntity(amount > 0
                ? Loc.GetString("atm-popup-deposited", ("amount", amount))
                : Loc.GetString("atm-popup-deposit-refused"),
            ent,
            args.User);
    }

    private void OnBreakage(Entity<AtmComponent> ent, ref BreakageEventArgs args)
    {
        // The card slot throws the card out on its own, see ejectOnBreak in the prototype.
        SetBroken(ent, true);
        ent.Comp.UnlockedCard = null;
        _ui.CloseUi(ent.Owner, AtmUiKey.Key);
    }

    private void OnRepaired(Entity<AtmComponent> ent, ref RepairedEvent args)
    {
        SetBroken(ent, false);
    }

    private void OnUnlock(Entity<AtmComponent> ent, ref AtmUnlockMessage args)
    {
        LocId? error = null;
        if (!CanUse(ent))
            error = "atm-error-not-working";
        else if (ent.Comp.CardSlot.Item is not { } card || !TryGetAccount(ent, out var station, out var account))
            error = "atm-error-no-account";
        else
        {
            // Strings from the network can be null.
            var result = _bank.TryUsePin(station.Value, account, args.Pin ?? string.Empty, args.Actor);
            if (result == PersonalBankResult.Success)
                ent.Comp.UnlockedCard = card;
            else
                error = PersonalBankSystem.GetErrorLocId(result);
        }

        UpdateUi(ent, error);
    }

    private void OnWithdraw(Entity<AtmComponent> ent, ref AtmWithdrawMessage args)
    {
        var error = TryGetUnlockedAccount(ent, out var station, out var account);
        if (error == null)
        {
            var result = _bank.TryWithdraw(station!.Value, account!, args.Amount, Transform(ent).Coordinates, args.Actor);
            if (result == PersonalBankResult.Success)
            {
                _audio.PlayPvs(ent.Comp.CashSound, ent);
                StartPrinting(ent);
                _popup.PopupEntity(Loc.GetString("atm-popup-withdrawn", ("amount", args.Amount)), ent, args.Actor);
            }
            else
            {
                error = PersonalBankSystem.GetErrorLocId(result);
            }
        }

        UpdateUi(ent, error);
    }

    private void OnLink(Entity<AtmComponent> ent, ref AtmLinkMessage args)
    {
        LocId? error = null;
        if (!CanUse(ent))
            error = "atm-error-not-working";
        else if (ent.Comp.CardSlot.Item is not { } card)
            error = "atm-error-no-card";
        else
        {
            var result = _bank.TryLinkCard(args.AccountNumber, args.Pin ?? string.Empty, card, args.Actor);
            if (result == PersonalBankResult.Success)
            {
                // The PIN was just entered, so the account opens right away, and the card now needs it to come out.
                ent.Comp.UnlockedCard = card;
                UpdateCardLock(ent);
                _popup.PopupEntity(Loc.GetString("atm-popup-linked"), ent, args.Actor);
            }
            else
            {
                error = PersonalBankSystem.GetErrorLocId(result);
            }
        }

        UpdateUi(ent, error);
    }

    /// <summary>
    /// Gives the card back into the user's hands. A card without an account comes out freely.
    /// </summary>
    private void OnEject(Entity<AtmComponent> ent, ref AtmEjectMessage args)
    {
        if (ent.Comp.CardSlot.Item == null)
            return;

        if (TryGetAccount(ent, out var station, out var account))
        {
            var result = _bank.TryUsePin(station.Value, account, args.Pin ?? string.Empty, args.Actor);
            if (result != PersonalBankResult.Success)
            {
                UpdateUi(ent, PersonalBankSystem.GetErrorLocId(result));
                return;
            }
        }

        _itemSlots.SetLock(ent.Owner, ent.Comp.CardSlot, false);
        if (!_itemSlots.TryEjectToHands(ent, ent.Comp.CardSlot, args.Actor))
            UpdateCardLock(ent);
    }

    /// <summary>
    /// Runs the printing animation for a while; a second withdrawal restarts its timer.
    /// </summary>
    private void StartPrinting(Entity<AtmComponent> ent)
    {
        EnsureComp<AtmPrintingComponent>(ent).End = _timing.CurTime + ent.Comp.PrintDuration;
        _appearance.SetData(ent, AtmVisuals.Printing, true);
    }

    /// <summary>
    /// Stops the printing animations that are over. Only ATMs printing right now have the component.
    /// </summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<AtmPrintingComponent>();
        while (query.MoveNext(out var uid, out var printing))
        {
            if (curTime < printing.End)
                continue;

            _appearance.SetData(uid, AtmVisuals.Printing, false);
            RemCompDeferred<AtmPrintingComponent>(uid);
        }
    }

    private void OnPayFine(Entity<AtmComponent> ent, ref AtmPayFineMessage args)
    {
        var error = TryGetUnlockedAccount(ent, out var station, out var account);
        if (error == null)
        {
            error = _fines.TryPayUnlocked(station!.Value, account!, args.FineId, args.Actor);
            if (error == null)
                _popup.PopupEntity(Loc.GetString("atm-popup-fine-paid"), ent, args.Actor);
        }

        UpdateUi(ent, error);
    }

    private void OnAccountChanged(ref PersonalBankAccountChangedEvent args)
    {
        UpdateOpenUis();
    }

    private void OnFinesChanged(ref FinesChangedEvent args)
    {
        UpdateOpenUis();
    }

    private void UpdateOpenUis()
    {
        var query = EntityQueryEnumerator<AtmComponent>();
        while (query.MoveNext(out var uid, out var atm))
        {
            if (_ui.IsUiOpen(uid, AtmUiKey.Key))
                UpdateUi((uid, atm), null);
        }
    }

    private bool CanUse(Entity<AtmComponent> ent)
    {
        return !ent.Comp.Broken && _power.IsPowered(ent.Owner);
    }

    /// <summary>
    /// Finds the account opened by the card in the slot.
    /// </summary>
    private bool TryGetAccount(Entity<AtmComponent> ent,
        [NotNullWhen(true)] out Entity<PersonalBankComponent>? station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = null;
        account = null;

        return ent.Comp.CardSlot.Item is { } card
               && _bank.TryGetCardAccount(card, out station, out account);
    }

    /// <summary>
    /// Finds the account of the card in the slot, if its PIN was entered.
    /// </summary>
    /// <returns>Why the account can't be used, or null if it can.</returns>
    private LocId? TryGetUnlockedAccount(Entity<AtmComponent> ent,
        out Entity<PersonalBankComponent>? station,
        out PersonalBankAccount? account)
    {
        station = null;
        account = null;

        if (!CanUse(ent))
            return "atm-error-not-working";

        if (!TryGetAccount(ent, out station, out account))
            return "atm-error-no-account";

        if (ent.Comp.UnlockedCard == null || ent.Comp.UnlockedCard != ent.Comp.CardSlot.Item)
            return "atm-error-locked";

        return null;
    }

    private string? GetCardName(EntityUid? item)
    {
        if (item == null)
            return null;

        return _idCard.TryGetIdCard(item.Value, out var card) && card.Comp.FullName is { } name
            ? name
            : Name(item.Value);
    }

    private void UpdateUi(Entity<AtmComponent> ent, LocId? error)
    {
        var item = ent.Comp.CardSlot.Item;
        AtmStatus status;
        if (item == null)
            status = AtmStatus.NoCard;
        else if (!TryGetAccount(ent, out _, out _))
            status = AtmStatus.NoAccount;
        else
            status = ent.Comp.UnlockedCard == item ? AtmStatus.Unlocked : AtmStatus.Locked;

        var state = new AtmUiState(status, GetCardName(item))
        {
            Error = error,
            WithdrawPresets = ent.Comp.WithdrawPresets,
        };

        if (status != AtmStatus.NoCard && TryGetAccount(ent, out _, out var account))
        {
            state.AccountNumber = account.Number;
            state.OwnerName = account.OwnerName;

            // Without the PIN the ATM tells nothing about the money.
            if (status == AtmStatus.Unlocked)
            {
                state.Balance = account.Balance;
                state.Frozen = account.Frozen;
                state.Fines = _fines.GetFines(null, account.Number);
                state.History = new(account.History);
                state.History.Reverse();
            }
        }

        _ui.SetUiState(ent.Owner, AtmUiKey.Key, state);
    }
}
