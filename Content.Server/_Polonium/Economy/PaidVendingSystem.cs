using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Content.Shared.Popups;
using Content.Shared.Station.Systems;
using Content.Shared.VendingMachines;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Charges the personal account of the ID card the user carries, without a PIN, like a contactless card.
/// The money goes to the department account of the machine's station.
/// </summary>
public sealed partial class PaidVendingSystem : SharedPaidVendingSystem
{
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedVendingMachineSystem _vending = default!;
    [Dependency] private StationSystem _station = default!;

    protected override bool TryPay(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntProtoId item, int price)
    {
        if (!TryCharge(machine, user, item, price, machine.Comp.Account, out var message))
        {
            Refuse(machine, user, message);
            return false;
        }

        _popup.PopupEntity(message, machine, user);
        _ui.ServerSendUiMessage(machine.Owner, VendingMachineUiKey.Key, new PaidVendResultMessage(true), user);
        return true;
    }

    /// <summary>
    /// Takes the price from the personal account of whoever buys something at a machine and passes it on to a department.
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
        if (!_idCard.TryFindIdCard(user, out var card)
            || !_bank.TryGetCardAccount(card.Value, out var bank, out var account))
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

        // A machine off any station, or on one without department accounts, keeps nothing: the money leaves the round.
        if (_station.GetOwningStation(machine) is { } station
            && TryComp<StationBankAccountComponent>(station, out var departments)
            && _cargo.TryGetAccount((station, departments), department, out _))
        {
            _cargo.UpdateBankAccount((station, departments), price, department);
        }

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {price} spesos from account {account.Number} for {item} at {ToPrettyString(machine):machine}");

        message = Loc.GetString("paid-vending-paid", ("price", price));
        return true;
    }

    private void Refuse(EntityUid machine, EntityUid user, string message)
    {
        _popup.PopupEntity(message, machine, user);
        // no user: the client didn't predict the vend, so the user must hear the server's deny sound too
        _vending.Deny(machine);
        _ui.ServerSendUiMessage(machine, VendingMachineUiKey.Key, new PaidVendResultMessage(false), user);
    }
}
