using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Cargo;
using Content.Shared._Polonium.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Database;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Station.Components;
using Content.Shared.Station.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Cargo orders paid from a personal account. The order is approved at once, so its crate appears
/// on a trade station pallet straight away and Cargo only has to bring it. Orders can't be cancelled,
/// and nothing is charged when the crate can't be placed.
/// </summary>
public sealed partial class PrivateOrderSystem : EntitySystem
{
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private EconomySummarySystem _summary = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private PrivateOrderCatalogSystem _catalog = default!;
    [Dependency] private CargoPriceMultiplierSystem _priceMultiplier = default!;
    [Dependency] private SharedRadioSystem _radio = default!;
    [Dependency] private StationSystem _station = default!;

    /// <summary>
    /// The department that ships the order and keeps the markup.
    /// </summary>
    private static readonly ProtoId<CargoAccountPrototype> CargoAccount = "Cargo";

    /// <summary>
    /// Places the order and charges the account. Checks no PIN: NanoBank asks for it once, at login.
    /// </summary>
    /// <returns>Why the order failed, or null if it was placed.</returns>
    public LocId? TryOrder(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        ProtoId<CargoProductPrototype> productId,
        string reason,
        EntityUid user)
    {
        if (!_proto.TryIndex(productId, out var product) || !_catalog.IsAvailable(productId))
            return "private-order-error-unavailable";

        if (reason.Length > PrivateOrderCatalogSystem.MaxReasonLength)
            return "private-order-error-reason-too-long";

        if (!TryComp<StationCargoOrderDatabaseComponent>(station, out var orders)
            || !TryComp<StationBankAccountComponent>(station, out var departments)
            || !TryComp<StationDataComponent>(station, out var data)
            || !orders.Orders.ContainsKey(CargoAccount))
            return "private-order-error-no-cargo";

        if (account.Frozen)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.Frozen);

        var price = _catalog.GetPrice(station, product);

        if (price > account.Balance)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.InsufficientFunds);

        // The reason ends up in the markup of the printed order, so it can't format it.
        if (!_cargo.AddAndApproveOrder(station,
                product,
                1,
                account.OwnerName,
                FormattedMessage.EscapeText(reason),
                Loc.GetString("private-order-approver"),
                orders,
                CargoAccount,
                (station, data)))
        {
            // A failed order stays in the database as approved and would take a slot of the queue for good.
            _cargo.RemoveOrder(station, CargoAccount, orders.NumOrdersCreated, orders);
            return "private-order-error-no-pallet";
        }

        _bank.AdjustBalance(station, account, -price, PersonalBankTransactionKind.PrivateOrder, product.Name);
        // The crate costs what a department order costs and that money leaves the round, so Cargo keeps
        // only the markup. Paying Cargo the whole price would make crates free for whoever runs its budget.
        _cargo.UpdateBankAccount((station, departments), price - _priceMultiplier.GetBuyCost(station, product), CargoAccount);
        _summary.Add(station, EconomyTotal.PrivateOrders, price);

        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} paid {price} spesos from account {account.Number} ({account.OwnerName}) for a private order of {product.ID}");

        Announce((station, data), product, account.OwnerName);
        return null;
    }

    private void Announce(Entity<StationDataComponent> station, CargoProductPrototype product, string buyer)
    {
        // Radio needs a source on a map; the station entity itself has no position.
        if (_station.GetLargestGrid((station.Owner, station.Comp)) is not { } grid)
            return;

        var message = Loc.GetString("private-order-radio", ("product", product.Name), ("buyer", buyer));
        _radio.SendRadioMessage(station, message, _proto.Index(CargoAccount).RadioChannel, grid);
    }
}
