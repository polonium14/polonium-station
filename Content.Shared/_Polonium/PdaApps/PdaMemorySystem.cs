using Content.Shared.Administration.Logs;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// Handles memory cards in PDAs. A card can only be taken out or swapped if the installed programs still fit afterwards.
/// </summary>
public sealed partial class PdaMemorySystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PdaMemorySlotComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<PdaMemorySlotComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<PdaMemorySlotComponent, CartridgeLoaderGetDiskSpaceEvent>(OnGetDiskSpace);
        SubscribeLocalEvent<PdaMemorySlotComponent, ItemSlotEjectAttemptEvent>(OnEjectAttempt);
        // The slot itself doesn't know which card comes in when it asks whether the old one may leave, so swapping is done here.
        SubscribeLocalEvent<PdaMemorySlotComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(ItemSlotsSystem), typeof(CartridgeLoaderSystem)]);
        SubscribeLocalEvent<PdaMemoryCardComponent, ExaminedEvent>(OnCardExamined);
    }

    private void OnInit(Entity<PdaMemorySlotComponent> ent, ref ComponentInit args)
    {
        _itemSlots.AddItemSlot(ent.Owner, PdaMemorySlotComponent.SlotId, ent.Comp.Slot);
    }

    private void OnRemove(Entity<PdaMemorySlotComponent> ent, ref ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.Slot);
    }

    private void OnGetDiskSpace(Entity<PdaMemorySlotComponent> ent, ref CartridgeLoaderGetDiskSpaceEvent args)
    {
        if (args.DiskSpace is { } builtIn && TryComp<PdaMemoryCardComponent>(ent.Comp.Slot.Item, out var card))
            args.DiskSpace = Math.Max(builtIn, card.Capacity);
    }

    private void OnEjectAttempt(Entity<PdaMemorySlotComponent> ent, ref ItemSlotEjectAttemptEvent args)
    {
        if (args.Slot != ent.Comp.Slot
            || !TryComp<CartridgeLoaderComponent>(ent, out var loader)
            || FitsIn((ent, loader), loader.DiskSpace))
            return;

        args.Cancelled = true;
    }

    private void OnInteractUsing(Entity<PdaMemorySlotComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !TryComp<PdaMemoryCardComponent>(args.Used, out var card)
            || !TryComp<CartridgeLoaderComponent>(ent, out var loader)
            || ent.Comp.Slot.ContainerSlot is not { } container)
            return;

        args.Handled = true;

        if (loader.DiskSpace is not { } builtIn || builtIn >= card.Capacity)
        {
            _popup.PopupEntity(Loc.GetString("pda-memory-popup-useless"), ent, args.User);
            return;
        }

        if (!FitsIn((ent, loader), card.Capacity))
        {
            _popup.PopupEntity(Loc.GetString("pda-memory-popup-too-small"), ent, args.User);
            return;
        }

        if (!_hands.TryDrop(args.User, args.Used))
            return;

        var old = container.ContainedEntity;
        if (old != null)
            _container.Remove(old.Value, container);

        _container.Insert(args.Used, container);

        if (old != null)
            _hands.PickupOrDrop(args.User, old.Value);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.User):player} inserted {ToPrettyString(args.Used):card} into {ToPrettyString(ent):pda}, replacing {ToPrettyString(old):old}");
        _audio.PlayPredicted(ent.Comp.Slot.InsertSound, ent, args.User);
        _popup.PopupEntity(Loc.GetString("pda-memory-popup-inserted", ("capacity", card.Capacity)), ent, args.User);
    }

    private void OnCardExamined(Entity<PdaMemoryCardComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("pda-memory-card-examine", ("capacity", ent.Comp.Capacity)));
    }

    /// <summary>
    /// Whether the memory card can be taken out without losing room for the installed programs.
    /// </summary>
    public bool CanRemoveCard(Entity<PdaMemorySlotComponent?, CartridgeLoaderComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp1, ref ent.Comp2, false)
               && ent.Comp1.Slot.HasItem
               && FitsIn((ent, ent.Comp2), ent.Comp2.DiskSpace);
    }

    /// <summary>
    /// Whether the PDA has a memory card in it.
    /// </summary>
    public bool HasCard(Entity<PdaMemorySlotComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) && ent.Comp.Slot.HasItem;
    }

    private bool FitsIn(Entity<CartridgeLoaderComponent> ent, int? capacity)
    {
        return capacity is not { } space || _cartridgeLoader.UsedDiskSpace(ent) <= space;
    }
}
