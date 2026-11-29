using System.Diagnostics.CodeAnalysis;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Checks and makes payments through payment terminals. Every operation needs the ID card the user carries,
/// and everything that moves money or changes the owner needs its PIN.
/// </summary>
public sealed partial class PaymentTerminalSystem : SharedPaymentTerminalSystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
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
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalLinkMessage>(OnLink);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalUnlinkMessage>(OnUnlink);
        SubscribeLocalEvent<PaymentTerminalComponent, PaymentTerminalPayMessage>(OnPay);
    }

    /// <summary>
    /// A tool unlinks the terminal; an ID card or PDA opens it for paying, like tapping a card on a reader.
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

        if (!_idCard.TryGetIdCard(args.Used, out _))
            return;

        _ui.OpenUi(ent.Owner, PaymentTerminalUiKey.Key, args.User);
        args.Handled = true;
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

    private void OnSetAmount(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalSetAmountMessage args)
    {
        if (!TryGetOwnAccount(ent, args.Actor, out _))
            return;

        if (args.Amount < 0 || args.Amount > ent.Comp.MaxAmount)
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-invalid-amount", ("max", ent.Comp.MaxAmount)), ent, args.Actor);
            return;
        }

        SetAmount(ent, args.Amount);
    }

    private void OnLink(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalLinkMessage args)
    {
        if (ent.Comp.OwnerAccount != null)
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-already-linked"), ent, args.Actor);
            return;
        }

        if (!TryGetUserAccount(ent, args.Actor, out var station, out var account))
            return;

        var result = _bank.TryUsePin(station, account, args.Pin, args.Actor);
        if (result != PersonalBankResult.Success)
        {
            _popup.PopupEntity(Loc.GetString(PersonalBankSystem.GetErrorLocId(result)), ent, args.Actor);
            return;
        }

        SetOwner(ent, account.Number, account.OwnerName);
        _popup.PopupEntity(Loc.GetString("payment-terminal-linked"), ent, args.Actor);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} linked {ToPrettyString(ent):terminal} to account {account.Number} ({account.OwnerName})");
    }

    private void OnUnlink(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalUnlinkMessage args)
    {
        if (!TryGetOwnAccount(ent, args.Actor, out var owner))
            return;

        var result = _bank.TryUsePin(owner.Value.Station, owner.Value.Account, args.Pin, args.Actor);
        if (result != PersonalBankResult.Success)
        {
            _popup.PopupEntity(Loc.GetString(PersonalBankSystem.GetErrorLocId(result)), ent, args.Actor);
            return;
        }

        ClearOwner(ent);
        _popup.PopupEntity(Loc.GetString("payment-terminal-unlinked"), ent, args.Actor);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} unlinked {ToPrettyString(ent):terminal} from their account {owner.Value.Account.Number}");
    }

    private void OnPay(Entity<PaymentTerminalComponent> ent, ref PaymentTerminalPayMessage args)
    {
        if (ent.Comp.OwnerAccount is not { } owner || ent.Comp.Amount <= 0)
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-nothing-to-pay"), ent, args.Actor);
            return;
        }

        if (!TryGetUserAccount(ent, args.Actor, out var station, out var account))
            return;

        var amount = ent.Comp.Amount;
        var result = _bank.TryTransfer(station, account, owner, amount, args.Pin, args.Actor);
        if (result != PersonalBankResult.Success)
        {
            _popup.PopupEntity(Loc.GetString(PersonalBankSystem.GetErrorLocId(result)), ent, args.Actor);
            return;
        }

        SetAmount(ent, 0);
        _summary.Add(station, EconomyTotal.Terminals, amount);
        _popup.PopupEntity(Loc.GetString("payment-terminal-paid",
                ("amount", amount),
                ("owner", ent.Comp.OwnerName ?? string.Empty)),
            ent);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(args.Actor):user} paid {amount} spesos from account {account.Number} to account {owner} with {ToPrettyString(ent):terminal}");
    }

    /// <summary>
    /// Finds the account of the user's ID card, or tells them that they need one.
    /// </summary>
    private bool TryGetUserAccount(EntityUid terminal,
        EntityUid user,
        out Entity<PersonalBankComponent> station,
        [NotNullWhen(true)] out PersonalBankAccount? account)
    {
        station = default;
        account = null;
        if (_idCard.TryFindIdCard(user, out var card)
            && _bank.TryGetCardAccount(card, out var bank, out account))
        {
            station = bank.Value;
            return true;
        }

        _popup.PopupEntity(Loc.GetString("payment-terminal-no-account"), terminal, user);
        return false;
    }

    /// <summary>
    /// Finds the user's account if it is the one the terminal pays into. Owner-only actions are ignored otherwise.
    /// </summary>
    private bool TryGetOwnAccount(Entity<PaymentTerminalComponent> ent,
        EntityUid user,
        [NotNullWhen(true)] out (Entity<PersonalBankComponent> Station, PersonalBankAccount Account)? owner)
    {
        owner = null;
        if (ent.Comp.OwnerAccount == null || !TryGetUserAccount(ent, user, out var station, out var account))
            return false;

        if (account.Number != ent.Comp.OwnerAccount)
        {
            _popup.PopupEntity(Loc.GetString("payment-terminal-not-owner"), ent, user);
            return false;
        }

        owner = (station, account);
        return true;
    }
}
