using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Station.Systems;
using Content.Shared.VendingMachines;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Takes the price from the cash put into the machine, or from the personal account of the ID card the buyer tapped
/// on it, without a PIN, like a contactless card. The money goes to the department account of the machine's station.
/// </summary>
public sealed partial class PaidVendingSystem : SharedPaidVendingSystem
{
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedVendingMachineSystem _vending = default!;
    [Dependency] private StationSystem _station = default!;

    protected override bool TryPay(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntProtoId item, int price)
    {
        if (machine.Comp.Cards.TryGetValue(user, out var card))
            return TryPayByCard(machine, user, card, item, price);

        var credit = GetCreditFor(machine, user);
        if (credit == 0)
        {
            Refuse(machine, user, Loc.GetString(GetCredit(machine) > 0 ? "paid-vending-cash-busy" : "paid-vending-pay-first"));
            return false;
        }

        if (credit < price)
        {
            Refuse(machine, user, Loc.GetString("paid-vending-not-enough-cash", ("price", price), ("credit", credit)));
            return false;
        }

        _itemSlots.TryGetSlot(machine.Owner, CashSlot, out var slot);
        _stack.ReduceCount(slot!.Item!.Value, price);
        // Left behind cash becomes the buyer's, and spent cash belongs to nobody.
        SetCashOwner(machine, credit > price ? user : null);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {price} spesos in cash for {item} at {ToPrettyString(machine):machine}, {credit - price} left in it");
        if (_station.GetOwningStation(machine) is { } station)
            _summary.Add(station, EconomyTotal.Vending, price);

        Paid(machine, user, price, Loc.GetString("paid-vending-paid-cash", ("price", price), ("credit", credit - price)));
        return true;
    }

    private bool TryPayByCard(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntityUid card, EntProtoId item, int price)
    {
        // The card stays tapped while the window is open, so it may have been handed over in the meantime.
        if (Deleted(card) || !_transform.ContainsEntity(user, card))
        {
            ForgetCard(machine, user);
            Refuse(machine, user, Loc.GetString("paid-vending-card-gone"));
            return false;
        }

        if (!TryChargeCard(machine, user, card, item, price, out var message))
        {
            Refuse(machine, user, message);
            return false;
        }

        Paid(machine, user, price, message);
        return true;
    }

    /// <summary>
    /// Takes the price from the account of the ID card the buyer carries and passes it on to a department.
    /// For machines that sell things without a <see cref="PaidVendingMachineComponent"/>.
    /// </summary>
    /// <param name="message">What to tell the buyer, also when they cannot pay.</param>
    public bool TryCharge(
        EntityUid machine,
        EntityUid user,
        EntProtoId item,
        int price,
        ProtoId<CargoAccountPrototype> department,
        out string message)
    {
        if (!_idCard.TryFindIdCard(user, out var card))
        {
            message = Loc.GetString("paid-vending-no-account");
            return false;
        }

        if (!TryChargeCard(machine, user, card.Value, item, price, out message))
            return false;

        PayDepartment(machine, price, department);
        return true;
    }

    private bool TryChargeCard(EntityUid machine, EntityUid user, EntityUid card, EntProtoId item, int price, out string message)
    {
        if (!_bank.TryGetCardAccount(card, out var bank, out var account))
        {
            message = Loc.GetString("paid-vending-no-account");
            return false;
        }

        if (account.Frozen)
        {
            message = Loc.GetString("paid-vending-frozen");
            return false;
        }

        if (account.Balance < price)
        {
            message = Loc.GetString("paid-vending-insufficient-funds",
                ("price", price),
                ("balance", account.Balance));
            return false;
        }

        var itemName = _proto.TryIndex(item, out var itemProto) ? itemProto.Name : item.Id;
        _bank.AdjustBalance(bank.Value, account, -price, PersonalBankTransactionKind.Purchase, itemName);
        _summary.Add(bank.Value, EconomyTotal.Vending, price);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {price} spesos from account {account.Number} for {item} at {ToPrettyString(machine):machine}");
        message = Loc.GetString("paid-vending-paid", ("price", price));
        return true;
    }

    /// <summary>
    /// Pays the sale to the machine's department, whichever way the buyer paid.
    /// </summary>
    private void Paid(Entity<PaidVendingMachineComponent> machine, EntityUid user, int price, string message)
    {
        PayDepartment(machine, price, machine.Comp.Account);
        _popup.PopupEntity(message, machine, user);
        _ui.ServerSendUiMessage(machine.Owner, VendingMachineUiKey.Key, new PaidVendResultMessage(true), user);
    }

    private void PayDepartment(EntityUid machine, int price, ProtoId<CargoAccountPrototype> department)
    {
        // A machine off any station, or on one without department accounts, keeps nothing: the money leaves the round.
        if (_station.GetOwningStation(machine) is { } station
            && TryComp<StationBankAccountComponent>(station, out var departments)
            && _cargo.TryGetAccount((station, departments), department, out _))
        {
            _cargo.UpdateBankAccount((station, departments), price, department);
        }
    }

    protected override void OnCardTapped(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntityUid card)
    {
        if (!_bank.TryGetCardAccount(card, out _, out var account))
        {
            ForgetCard(machine, user);
            _popup.PopupEntity(Loc.GetString("paid-vending-no-account"), machine, user);
            return;
        }

        _popup.PopupEntity(Loc.GetString("paid-vending-card-tapped", ("number", account.Number)), machine, user);
    }

    private void Refuse(EntityUid machine, EntityUid user, string message)
    {
        _popup.PopupEntity(message, machine, user);
        // no user: the client didn't predict the vend, so the user must hear the server's deny sound too
        _vending.Deny(machine);
        _ui.ServerSendUiMessage(machine, VendingMachineUiKey.Key, new PaidVendResultMessage(false), user);
    }
}
