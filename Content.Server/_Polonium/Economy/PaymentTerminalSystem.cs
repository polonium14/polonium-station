using System.Diagnostics.CodeAnalysis;
using Content.Shared.GameTicking;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Runs payments through payment terminals. Anyone holding the terminal types the amount; the card tapped on it
/// pays, and only whoever tapped it can enter its PIN. Linking and unlinking work the same way.
/// </summary>
public sealed partial class PaymentTerminalSystem : SharedPaymentTerminalSystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaymentTerminalComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalResetDoAfterEvent>(OnResetDoAfter);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalSetAmountMessage>(OnSetAmount);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalPinMessage>(OnPin);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalCancelMessage>(OnCancel);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalUnlinkMessage>(OnUnlink);
    }

    /// <summary>
    /// A tool unlinks the terminal; an ID card or PDA is tapped on it.
    /// </summary>
    private void OnInteractUsing(Entity<PaymentTerminalComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (_tool.HasQuality(args.Used, ent.Comp.ResetQuality))
        {
            if (ent.Comp.OwnerAccount == null)
                return;

            args.Handled = _tool.UseTool(args.Used,
                args.User,
                ent,
                (float) ent.Comp.ResetDelay.TotalSeconds,
                [ent.Comp.ResetQuality],
                new PaymentTerminalResetDoAfterEvent());
            return;
        }

        if (!_idCard.TryGetIdCard(args.Used, out var card))
            return;

        args.Handled = true;
        TapCard(ent, args.User, card.Value);
    }

    /// <summary>
    /// The card starts the step the terminal waits for: paying the amount, linking or unlinking. Its holder
    /// gets the terminal's window to enter the PIN; tapping the same card again only reopens it.
    /// </summary>
    public void TapCard(Entity<PaymentTerminalComponent> ent, EntityUid user, EntityUid card)
    {
        if (!_bank.TryGetCardAccount(card, out _, out var account))
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-no-account"), ent, user);
            return;
        }

        var comp = ent.Comp;
        if (comp.Customer != null)
        {
            if (comp.Customer != user || comp.CustomerAccount != account.Number)
            {
                _popup.PopupEntity(Loc.GetString("payment-terminal-busy"), ent, user);
                return;
            }

            _ui.OpenUi(ent.Owner, PaymentTerminalUiKey.Key, user);
            return;
        }

        PaymentTerminalStage next;
        switch (comp.Stage)
        {
            case PaymentTerminalStage.Idle when comp.OwnerAccount == null:
                next = PaymentTerminalStage.LinkPin;
                break;
            case PaymentTerminalStage.AwaitingCard:
                next = PaymentTerminalStage.AwaitingPin;
                break;
            case PaymentTerminalStage.UnlinkCard when account.Number == comp.OwnerAccount:
                next = PaymentTerminalStage.UnlinkPin;
                break;
            case PaymentTerminalStage.UnlinkCard:
                _popup.PopupEntity(Loc.GetString("payment-terminal-not-owner"), ent, user);
                return;
            default:
                _popup.PopupEntity(Loc.GetString("payment-terminal-no-amount"), ent, user);
                return;
        }

        SetCustomer(ent, next, user, account.Number, account.OwnerName);
        _ui.OpenUi(ent.Owner, PaymentTerminalUiKey.Key, user);
    }

    private void OnResetDoAfter(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalResetDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || ent.Comp.OwnerAccount is not { } owner)
            return;

        args.Handled = true;
        ClearOwner(ent);
        _popup.PopupEntity(Loc.GetString("payment-terminal-reset"), ent, args.User);
        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(args.User):user} unlinked {ToPrettyString(ent):terminal} from account {owner} with a tool");
    }

    /// <summary>
    /// Anyone holding the terminal can type the amount: the money always goes to the linked account. A customer
    /// with the window open can't, so they can't lower the price before paying. It can't change while a customer
    /// enters their PIN.
    /// </summary>
    private void OnSetAmount(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalSetAmountMessage args)
    {
        if (ent.Comp.OwnerAccount == null
            || ent.Comp.Stage is not (PaymentTerminalStage.Idle or PaymentTerminalStage.AwaitingCard or PaymentTerminalStage.Paid))
            return;

        if (!_hands.IsHolding(args.Actor, ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-hold-to-type"), ent, args.Actor);
            return;
        }

        if (args.Amount <= 0 || args.Amount > ent.Comp.MaxAmount)
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-invalid-amount", ("max", ent.Comp.MaxAmount)), ent, args.Actor);
            return;
        }

        SetAmount(ent, args.Amount);
    }

    private void OnCancel(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalCancelMessage args)
    {
        if (ent.Comp.Stage == PaymentTerminalStage.Idle)
            return;

        if (ent.Comp.Customer is { } customer && customer != args.Actor)
            _ui.CloseUi(ent.Owner, PaymentTerminalUiKey.Key, customer);

        Reset(ent);
    }

    private void OnUnlink(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalUnlinkMessage args)
    {
        if (ent.Comp.OwnerAccount == null || ent.Comp.Stage is not (PaymentTerminalStage.Idle or PaymentTerminalStage.Paid))
            return;

        Reset(ent);
        SetStage(ent, PaymentTerminalStage.UnlinkCard);
    }

    /// <summary>
    /// Only whoever tapped the card enters its PIN, and the PIN is checked against that card's account.
    /// </summary>
    private void OnPin(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalPinMessage args)
    {
        if (ent.Comp.Customer != args.Actor || !TryGetCustomerAccount(ent, out var station, out var account))
            return;

        switch (ent.Comp.Stage)
        {
            case PaymentTerminalStage.AwaitingPin:
                Pay(ent, args.Actor, args.Pin, station, account);
                break;
            case PaymentTerminalStage.LinkPin:
                Link(ent, args.Actor, args.Pin, station, account);
                break;
            case PaymentTerminalStage.UnlinkPin:
                Unlink(ent, args.Actor, args.Pin, station, account);
                break;
        }
    }

    private void Pay(Entity<PaymentTerminalComponent> ent,
        EntityUid user,
        string pin,
        Entity<PersonalBankComponent> station,
        PersonalBankAccount account)
    {
        if (ent.Comp.OwnerAccount is not { } owner)
            return;

        var amount = ent.Comp.Amount;
        var result = _bank.TryTransfer(station,
            account,
            owner,
            amount,
            pin,
            user,
            PersonalBankTransactionKind.CardPayment,
            PersonalBankTransactionKind.CardSale);

        if (result != PersonalBankResult.Success)
        {
            Fail(ent, result, () => SetAmount(ent, amount, PersonalBankSystem.GetErrorLocId(result)));
            return;
        }

        SetPaid(ent);
        _summary.Add(station, EconomyTotal.Terminals, amount);
        _audio.PlayPvs(ent.Comp.PaidSound, ent);
        _ui.CloseUi(ent.Owner, PaymentTerminalUiKey.Key, user);
        PrintReceipt(ent, user, account.OwnerName);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {amount} spesos from account {account.Number} to account {owner} with {ToPrettyString(ent):terminal}");
    }

    private void Link(Entity<PaymentTerminalComponent> ent,
        EntityUid user,
        string pin,
        Entity<PersonalBankComponent> station,
        PersonalBankAccount account)
    {
        var result = _bank.TryUsePin(station, account, pin, user);
        if (result != PersonalBankResult.Success)
        {
            Fail(ent, result, () => Reset(ent, PersonalBankSystem.GetErrorLocId(result)));
            return;
        }

        SetOwner(ent, account.Number, account.OwnerName);
        _popup.PopupEntity(Loc.GetString("payment-terminal-linked"), ent, user);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} linked {ToPrettyString(ent):terminal} to account {account.Number} ({account.OwnerName})");
    }

    private void Unlink(Entity<PaymentTerminalComponent> ent,
        EntityUid user,
        string pin,
        Entity<PersonalBankComponent> station,
        PersonalBankAccount account)
    {
        if (account.Number != ent.Comp.OwnerAccount)
            return;

        var result = _bank.TryUsePin(station, account, pin, user);
        if (result != PersonalBankResult.Success)
        {
            Fail(ent, result, () => Reset(ent, PersonalBankSystem.GetErrorLocId(result)));
            return;
        }

        ClearOwner(ent);
        _popup.PopupEntity(Loc.GetString("payment-terminal-unlinked"), ent, user);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} unlinked {ToPrettyString(ent):terminal} from their account {account.Number}");
    }

    /// <summary>
    /// A wrong PIN can be entered again; any other refusal ends the step with <paramref name="giveUp"/>.
    /// </summary>
    private void Fail(Entity<PaymentTerminalComponent> ent, PersonalBankResult result, Action giveUp)
    {
        _audio.PlayPvs(ent.Comp.ErrorSound, ent);
        if (result == PersonalBankResult.WrongPin)
            SetError(ent, PersonalBankSystem.GetErrorLocId(result));
        else
            giveUp();
    }

    /// <summary>
    /// Prints the receipt into the customer's hands, or next to them if their hands are full.
    /// </summary>
    private void PrintReceipt(Entity<PaymentTerminalComponent> ent, EntityUid customer, string customerName)
    {
        var receipt = SpawnNextToOrDrop(ent.Comp.ReceiptPrototype, customer);
        var comp = EnsureComp<PaymentReceiptComponent>(receipt);
        comp.Number = ent.Comp.Payments;
        comp.Amount = ent.Comp.Amount;
        comp.Seller = ent.Comp.OwnerName ?? string.Empty;
        comp.Customer = customerName;
        comp.Time = _gameTicker.RoundDuration();
        Dirty(receipt, comp);

        _hands.PickupOrDrop(customer, receipt);
        _audio.PlayPvs(ent.Comp.PrintSound, ent);
    }

    /// <summary>
    /// The account of the tapped card, if it still exists.
    /// </summary>
    private bool TryGetCustomerAccount(Entity<PaymentTerminalComponent> ent,
        out Entity<PersonalBankComponent> station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = default;
        account = null;
        if (ent.Comp.CustomerAccount is not { } number || !_bank.TryGetAccount(number, out var bank, out account))
            return false;

        station = bank.Value;
        return true;
    }
}
