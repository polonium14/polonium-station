using Content.Shared.Containers.ItemSlots;
using Content.Shared.Popups;
using Content.Shared.UserInterface;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Registers the card slot of the ATM on both sides, so inserting a card is predicted, keeps a broken ATM
/// closed and empty, and lets only one person use the ATM at a time.
/// </summary>
public abstract partial class SharedAtmSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AtmComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<AtmComponent, ComponentRemove>(OnComponentRemove);
        SubscribeLocalEvent<AtmComponent, ActivatableUIOpenAttemptEvent>(OnUiOpenAttempt);
        SubscribeLocalEvent<AtmComponent, ItemSlotInsertAttemptEvent>(OnInsertAttempt);
    }

    private void OnComponentInit(Entity<AtmComponent> ent, ref ComponentInit args)
    {
        _itemSlots.AddItemSlot(ent.Owner, AtmComponent.CardSlotId, ent.Comp.CardSlot);
    }

    private void OnComponentRemove(Entity<AtmComponent> ent, ref ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.CardSlot);
    }

    private void OnUiOpenAttempt(Entity<AtmComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        LocId? reason = null;
        if (ent.Comp.Broken)
            reason = "atm-popup-broken";
        else if (IsUsedByOther(ent, args.User))
            reason = "atm-popup-busy";

        if (reason == null)
            return;

        args.Cancel();
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString(reason), ent, args.User);
    }

    /// <summary>
    /// A broken ATM takes no card, and nobody puts a card in while someone else uses the ATM.
    /// Breaking it throws out the card that was inside.
    /// </summary>
    private void OnInsertAttempt(Entity<AtmComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (ent.Comp.Broken || args.User is { } user && IsUsedByOther(ent, user))
            args.Cancelled = true;
    }

    /// <summary>
    /// Whether someone other than <paramref name="user"/> has the ATM's window open.
    /// </summary>
    private bool IsUsedByOther(Entity<AtmComponent> ent, EntityUid user)
    {
        return _ui.IsUiOpen(ent.Owner, AtmUiKey.Key) && !_ui.IsUiOpen(ent.Owner, AtmUiKey.Key, user);
    }

    /// <summary>
    /// Breaks or repairs the ATM. A broken ATM takes no card and refuses every action.
    /// </summary>
    protected void SetBroken(Entity<AtmComponent> ent, bool broken)
    {
        if (ent.Comp.Broken == broken)
            return;

        ent.Comp.Broken = broken;
        Dirty(ent);
        _appearance.SetData(ent, AtmVisuals.Broken, broken);
    }
}
