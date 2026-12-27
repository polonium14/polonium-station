using Content.Shared._Polonium.VendingMachines;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.VendingMachines;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Prices of items in paid vending machines and how the buyer pays: cash put into the machine's cash slot,
/// or an ID card tapped on the machine. The server takes the money before the vend starts.
/// The client never predicts a paid vend, because only the server knows the balance.
/// </summary>
public abstract partial class SharedPaidVendingSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    /// <summary>
    /// The item slot that holds the cash put into a paid machine.
    /// </summary>
    public const string CashSlot = "paid_vending_cash";

    private readonly Dictionary<EntProtoId, int> _prices = new();

    /// <summary>
    /// Set while <see cref="OnInteractUsing"/> puts cash in, the only way a user may, so the cash always gets its owner.
    /// </summary>
    private bool _insertingCash;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaidVendingMachineComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<PaidVendingMachineComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<PaidVendingMachineComponent, VendingMachineVendAttemptEvent>(OnVendAttempt);
        SubscribeLocalEvent<PaidVendingMachineComponent, VendingMachineDamageEjectAttemptEvent>(OnDamageEjectAttempt);
        SubscribeLocalEvent<PaidVendingMachineComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(ItemSlotsSystem)]);
        SubscribeLocalEvent<PaidVendingMachineComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<PaidVendingMachineComponent, ItemSlotInsertAttemptEvent>(OnCashInsertAttempt);
        SubscribeLocalEvent<PaidVendingMachineComponent, ItemSlotEjectAttemptEvent>(OnCashEjectAttempt);
        Subs.BuiEvents<PaidVendingMachineComponent>(VendingMachineUiKey.Key, subs =>
        {
            subs.Event<BoundUIClosedEvent>(OnUiClosed);
            subs.Event<PaidVendEjectCashMessage>(OnEjectCash);
        });
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        LoadPrices();
    }

    private void OnInit(Entity<PaidVendingMachineComponent> ent, ref ComponentInit args)
    {
        if (ent.Comp.AllItemsFree)
            return;

        _itemSlots.AddItemSlot(ent.Owner, CashSlot, new ItemSlot
        {
            Name = "paid-vending-slot-cash",
            Whitelist = new EntityWhitelist { Components = ["Cash"] },
            // More cash is added to the cash inside, see OnInteractUsing, so the slot never swaps two stacks.
            Swap = false,
        });
    }

    private void OnRemove(Entity<PaidVendingMachineComponent> ent, ref ComponentRemove args)
    {
        if (_itemSlots.TryGetSlot(ent.Owner, CashSlot, out var slot))
            _itemSlots.RemoveItemSlot(ent.Owner, slot);
    }

    /// <summary>
    /// How many spesos are in the machine's cash slot, ready to pay for items or to come back as change.
    /// </summary>
    public int GetCredit(EntityUid machine)
    {
        return _itemSlots.TryGetSlot(machine, CashSlot, out var slot) && slot.Item is { } cash
            ? _stack.GetCount(cash)
            : 0;
    }

    /// <summary>
    /// Whether the user may pay with the cash inside and take it back: it is theirs, or nobody's.
    /// </summary>
    /// <remarks>
    /// Clients don't know who else has the window open, so this mustn't depend on it or the screen and the prediction
    /// would show someone else's cash as free.
    /// </remarks>
    public bool CanUseCash(Entity<PaidVendingMachineComponent> machine, EntityUid user)
    {
        return machine.Comp.CashOwner is not { } owner || owner == user || !Exists(owner);
    }

    /// <summary>
    /// How much of the cash inside the user can spend: all of it if <see cref="CanUseCash"/>, otherwise none.
    /// </summary>
    public int GetCreditFor(Entity<PaidVendingMachineComponent> machine, EntityUid user)
    {
        return CanUseCash(machine, user) ? GetCredit(machine) : 0;
    }

    protected void SetCashOwner(Entity<PaidVendingMachineComponent> machine, EntityUid? owner)
    {
        if (machine.Comp.CashOwner == owner)
            return;

        machine.Comp.CashOwner = owner;
        Dirty(machine);
    }

    /// <summary>
    /// Whether the user tapped a card on the machine and pays with it.
    /// </summary>
    public bool PaysByCard(PaidVendingMachineComponent machine, EntityUid user)
    {
        return machine.Cards.ContainsKey(user);
    }

    /// <summary>
    /// Cash put in switches the user to paying with cash and is added to the cash already inside, like the slot machine
    /// does. A tapped ID card, or a PDA with one, switches the user to paying with that card. Both open the machine.
    /// </summary>
    private void OnInteractUsing(Entity<PaidVendingMachineComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.AllItemsFree)
            return;

        if (HasComp<CashComponent>(args.Used))
        {
            if (!_itemSlots.TryGetSlot(ent.Owner, CashSlot, out var slot))
                return;

            // Only cash the machine takes switches the user away from their card.
            if (slot.Item is not { } cash)
            {
                // Like ItemSlots itself, it drops the cash first, as the hand won't let it go straight into the slot.
                _insertingCash = true;
                var inserted = _itemSlots.CanInsert(ent.Owner, slot, args.Used, args.User)
                               && _hands.TryDrop(args.User, args.Used)
                               && _itemSlots.TryInsert(ent.Owner, slot, args.Used, args.User, excludeUserAudio: true);
                _insertingCash = false;
                if (!inserted)
                    return;

                args.Handled = true;
                ForgetCard(ent, args.User);
                SetCashOwner(ent, args.User);
                OpenMachine(ent, args.User);
                return;
            }

            // Someone else's cash stays theirs, so nobody pays with it by adding a few spesos.
            if (!CanUseCash(ent, args.User))
            {
                args.Handled = true;
                _popup.PopupClient(Loc.GetString("paid-vending-cash-busy"), ent.Owner, args.User);
                return;
            }

            if (!_stack.TryMergeStacks(args.Used, cash, out _))
                return;

            args.Handled = true;
            ForgetCard(ent, args.User);
            SetCashOwner(ent, args.User);
            _audio.PlayPredicted(slot.InsertSound, ent.Owner, args.User);
            OpenMachine(ent, args.User);
            return;
        }

        if (!_idCard.TryGetIdCard(args.Used, out var card))
            return;

        args.Handled = true;
        ent.Comp.Cards[args.User] = card.Value;
        Dirty(ent);
        OpenMachine(ent, args.User);

        OnCardTapped(ent, args.User, card.Value);
    }

    /// <summary>
    /// Opens the machine for whoever pays. Closing it ends the card payment and gives the cash back, so paying without
    /// an open window would leave the cash owned by someone who walked away.
    /// </summary>
    private void OpenMachine(Entity<PaidVendingMachineComponent> ent, EntityUid user)
    {
        // The server opens the window: a predicted open would be raised again on the server.
        if (_net.IsServer)
            _ui.OpenUi(ent.Owner, VendingMachineUiKey.Key, user);
    }

    /// <summary>
    /// Tells the user which account the tapped card pays from, or that it can't pay. Only the server knows the accounts.
    /// </summary>
    protected virtual void OnCardTapped(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntityUid card)
    {
    }

    /// <summary>
    /// The card payment lasts while the user has the machine open, and the change comes back when they close it.
    /// </summary>
    private void OnUiClosed(Entity<PaidVendingMachineComponent> ent, ref BoundUIClosedEvent args)
    {
        ForgetCard(ent, args.Actor);

        if (!_net.IsServer || ent.Comp.CashOwner != args.Actor)
            return;

        // The server gives the cash back: a closed window isn't predicted.
        TryReturnCash(ent, args.Actor);
    }

    protected void ForgetCard(Entity<PaidVendingMachineComponent> ent, EntityUid user)
    {
        if (ent.Comp.Cards.Remove(user))
            Dirty(ent);
    }

    private void OnEjectCash(Entity<PaidVendingMachineComponent> ent, ref PaidVendEjectCashMessage args)
    {
        if (!CanUseCash(ent, args.Actor))
        {
            _popup.PopupClient(Loc.GetString("paid-vending-cash-busy"), ent.Owner, args.Actor);
            return;
        }

        TryReturnCash(ent, args.Actor);
    }

    /// <summary>
    /// Gives the cash in the slot back to the user and clears ownership only if the slot is now empty.
    /// </summary>
    private void TryReturnCash(Entity<PaidVendingMachineComponent> ent, EntityUid user)
    {
        if (_itemSlots.TryGetSlot(ent.Owner, CashSlot, out var slot)
            && slot.HasItem
            && !_itemSlots.TryEjectToHands(ent.Owner, slot, user))
        {
            return;
        }

        SetCashOwner(ent, null);
    }

    /// <summary>
    /// Users put cash in only by using it on the machine, so the slot's insert verbs, which skip
    /// <see cref="OnInteractUsing"/>, can't leave cash without an owner.
    /// </summary>
    private void OnCashInsertAttempt(Entity<PaidVendingMachineComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Slot.ID == CashSlot && args.User != null && !_insertingCash)
            args.Cancelled = true;
    }

    /// <summary>
    /// Nobody takes someone else's cash out with the slot's eject verb either.
    /// </summary>
    private void OnCashEjectAttempt(Entity<PaidVendingMachineComponent> ent, ref ItemSlotEjectAttemptEvent args)
    {
        if (args.Slot.ID == CashSlot && args.User is { } user && !CanUseCash(ent, user))
            args.Cancelled = true;
    }

    private void OnExamined(Entity<PaidVendingMachineComponent> ent, ref ExaminedEvent args)
    {
        var credit = GetCredit(ent);
        if (credit > 0)
            args.PushMarkup(Loc.GetString("paid-vending-examine-credit", ("amount", credit)));
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<VendingPriceTierPrototype>())
            LoadPrices();
    }

    private void LoadPrices()
    {
        _prices.Clear();
        foreach (var tier in _proto.EnumeratePrototypes<VendingPriceTierPrototype>())
        {
            foreach (var item in tier.Items)
            {
                if (!_prices.TryAdd(item, tier.Price))
                    Log.Error($"Item {item} is in more than one vending price tier, {tier.ID} is ignored for it.");
            }
        }
    }

    /// <summary>
    /// What the item costs in paid machines, or null if it is free.
    /// </summary>
    public int? GetPrice(EntProtoId item)
    {
        return _prices.TryGetValue(item, out var price) ? price : null;
    }

    /// <summary>
    /// What the item costs in this machine, or null if the machine is free or the item has no price.
    /// </summary>
    public int? GetPrice(Entity<PaidVendingMachineComponent?> machine, EntProtoId item)
    {
        if (!Resolve(machine, ref machine.Comp, false))
            return null;

        return GetPrice(machine.Comp, item);
    }

    /// <summary>
    /// What the item costs in a machine with this component, or null if it is free there.
    /// </summary>
    public int? GetPrice(PaidVendingMachineComponent machine, EntProtoId item)
    {
        return IsFreeIn(machine, item) ? null : GetPrice(item);
    }

    /// <summary>
    /// Whether the machine gives the item away on purpose, whatever it costs elsewhere.
    /// </summary>
    public bool IsFreeIn(PaidVendingMachineComponent machine, EntProtoId item)
    {
        return machine.AllItemsFree || machine.FreeItems.Contains(item);
    }

    private void OnVendAttempt(Entity<PaidVendingMachineComponent> ent, ref VendingMachineVendAttemptEvent args)
    {
        if (args.Cancelled || args.User is not { } user || GetPrice(ent.Comp, args.Item) is not { } price)
            return;

        // the client never predicts a paid vend, see TryPay
        args.Unpredicted = true;
        if (!TryPay(ent, user, args.Item, price))
            args.Cancelled = true;
    }

    /// <summary>
    /// Hitting or breaking a paid machine throws nothing out, otherwise its items could be beaten out for free.
    /// </summary>
    private void OnDamageEjectAttempt(Entity<PaidVendingMachineComponent> ent, ref VendingMachineDamageEjectAttemptEvent args)
    {
        if (!ent.Comp.AllItemsFree)
            args.Cancelled = true;
    }

    /// <summary>
    /// Takes the price from the user's account. Returns false to stop the vend.
    /// </summary>
    protected abstract bool TryPay(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntProtoId item, int price);
}
