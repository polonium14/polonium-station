using System.Linq;
using Content.Server._Polonium.Economy;
using Content.Server.Cargo.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Selling extracts to the crew. The buyer pays by card and the money goes to the science department.
/// </summary>
public sealed partial class SlimeExtractVendorSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PaidVendingSystem _payment = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private XenobiologyStockSystem _stock = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeExtractVendorComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SlimeExtractVendorComponent, EntityTerminatingEvent>(OnTerminating);
        SubscribeLocalEvent<SlimeExtractVendorComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SlimeExtractVendorComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SlimeExtractVendorComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<SlimeExtractVendorComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<SlimeExtractVendorComponent, BoundUIOpenedEvent>(OnUiOpened);

        Subs.BuiEvents<SlimeExtractVendorComponent>(SlimeExtractVendorUiKey.Key, subs =>
        {
            subs.Event<SlimeExtractVendorBuyMessage>(OnBuy);
            subs.Event<SlimeExtractVendorTakeMessage>(OnTake);
            subs.Event<SlimeExtractVendorSetPriceMessage>(OnSetPrice);
        });
    }

    private void OnInit(Entity<SlimeExtractVendorComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, SlimeExtractVendorComponent.StockContainer);
    }

    private void OnTerminating(Entity<SlimeExtractVendorComponent> ent, ref EntityTerminatingEvent args)
    {
        _stock.DropContents(GetStock(ent));
    }

    private BaseContainer GetStock(EntityUid uid)
    {
        return _container.GetContainer(uid, SlimeExtractVendorComponent.StockContainer);
    }

    #region Stock

    private void OnInteractUsing(Entity<SlimeExtractVendorComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_power.IsPowered(ent))
            return;

        // Only look inside bags for someone who is allowed to stock the machine.
        if (!_access.IsAllowed(args.User, ent))
        {
            if (!HasComp<SlimeExtractComponent>(args.Used))
                return;

            args.Handled = true;
            _popup.PopupEntity(Loc.GetString("slime-extract-vendor-no-access"), ent, args.User);
            return;
        }

        if (!_stock.TryLoad(args.Used, GetStock(ent), ent.Comp.MaxStock, CanSell, out var stored))
            return;

        args.Handled = true;
        if (stored == 0)
        {
            _popup.PopupEntity(Loc.GetString("slime-extract-vendor-full"), ent, args.User);
            return;
        }

        _popup.PopupEntity(Loc.GetString("slime-extract-vendor-stocked", ("count", stored)), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} put {stored} slime extracts up for sale in {ToPrettyString(ent):entity}");
    }

    /// <summary>
    /// Whether this is an extract that still works and is not about to go off.
    /// </summary>
    private bool CanSell(EntityUid uid)
    {
        return TryComp<SlimeExtractComponent>(uid, out var extract)
            && extract.Uses > 0
            && Prototype(uid) != null
            && !HasComp<SlimeExtractReactingComponent>(uid);
    }

    private EntityUid? FindExtract(EntityUid vendor, EntProtoId extract)
    {
        foreach (var uid in GetStock(vendor).ContainedEntities)
        {
            if (Prototype(uid)?.ID == extract.Id)
                return uid;
        }

        return null;
    }

    private void OnInserted(Entity<SlimeExtractVendorComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateUi(ent);
    }

    private void OnRemoved(Entity<SlimeExtractVendorComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdateUi(ent);
    }

    private void OnExamined(Entity<SlimeExtractVendorComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("slime-extract-vendor-examine", ("count", GetStock(ent).Count)));
    }

    #endregion

    #region Prices

    /// <summary>
    /// What one extract costs in this machine.
    /// </summary>
    public int GetPrice(Entity<SlimeExtractVendorComponent> ent, EntProtoId extract)
    {
        if (ent.Comp.Prices.TryGetValue(extract, out var price))
            return price;

        if (_prototype.TryIndex(extract, out var prototype)
            && prototype.TryComp<StaticPriceComponent>(out var value, _factory))
        {
            return Math.Clamp((int) value.Price, 1, ent.Comp.MaxPrice);
        }

        return ent.Comp.MaxPrice;
    }

    private void OnUiOpened(Entity<SlimeExtractVendorComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<SlimeExtractVendorComponent> ent)
    {
        if (TerminatingOrDeleted(ent) || !_ui.IsUiOpen(ent.Owner, SlimeExtractVendorUiKey.Key))
            return;

        var amounts = new Dictionary<string, int>();
        foreach (var uid in GetStock(ent).ContainedEntities)
        {
            if (Prototype(uid)?.ID is { } id)
                amounts[id] = amounts.GetValueOrDefault(id) + 1;
        }

        var offers = amounts
            .Select(pair => new SlimeExtractOffer(pair.Key, pair.Value, GetPrice(ent, pair.Key)))
            .ToList();
        _ui.SetUiState(ent.Owner, SlimeExtractVendorUiKey.Key, new SlimeExtractVendorState(offers, ent.Comp.MaxPrice));
    }

    private void Deny(Entity<SlimeExtractVendorComponent> ent, EntityUid user, string message)
    {
        _popup.PopupEntity(message, ent, user);
        _audio.PlayPvs(ent.Comp.DenySound, ent);
    }

    private void OnBuy(Entity<SlimeExtractVendorComponent> ent, ref SlimeExtractVendorBuyMessage args)
    {
        if (!_power.IsPowered(ent))
            return;

        if (FindExtract(ent, args.Extract) is not { } extract)
        {
            Deny(ent, args.Actor, Loc.GetString("slime-extract-vendor-sold-out"));
            return;
        }

        // The price can change while the buyer is making up their mind.
        var price = GetPrice(ent, args.Extract);
        if (price != args.Price)
        {
            Deny(ent, args.Actor, Loc.GetString("slime-extract-vendor-price-changed"));
            return;
        }

        if (!_payment.TryCharge(ent, args.Actor, args.Extract, price, ent.Comp.Department, out var message))
        {
            Deny(ent, args.Actor, message);
            return;
        }

        _popup.PopupEntity(message, ent, args.Actor);
        _audio.PlayPvs(ent.Comp.SellSound, ent);
        SpawnAtPosition(ent.Comp.SellEffect, Transform(ent).Coordinates);
        HandOver(ent, extract, args.Actor);
    }

    private void OnTake(Entity<SlimeExtractVendorComponent> ent, ref SlimeExtractVendorTakeMessage args)
    {
        if (!_power.IsPowered(ent)
            || !_access.IsAllowed(args.Actor, ent)
            || FindExtract(ent, args.Extract) is not { } extract)
        {
            return;
        }

        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):user} took {ToPrettyString(extract):item} out of {ToPrettyString(ent):entity}");
        HandOver(ent, extract, args.Actor);
    }

    private void HandOver(EntityUid vendor, EntityUid extract, EntityUid user)
    {
        _container.Remove(extract, GetStock(vendor));
        _hands.PickupOrDrop(user, extract);
    }

    private void OnSetPrice(Entity<SlimeExtractVendorComponent> ent, ref SlimeExtractVendorSetPriceMessage args)
    {
        // The client can send any ID, so only extracts that are really in there get a price.
        if (!_power.IsPowered(ent)
            || !_access.IsAllowed(args.Actor, ent)
            || args.Price < 1
            || args.Price > ent.Comp.MaxPrice
            || FindExtract(ent, args.Extract) == null)
        {
            return;
        }

        ent.Comp.Prices[args.Extract] = args.Price;
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):user} set the price of {args.Extract} to {args.Price} in {ToPrettyString(ent):entity}");
        UpdateUi(ent);
    }

    #endregion
}
