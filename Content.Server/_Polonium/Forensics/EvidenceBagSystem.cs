using Content.Shared._Polonium.Forensics;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Forensics;

public sealed partial class EvidenceBagSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EvidenceBagComponent, ComponentInit>(OnInit);
        // Before the click reaches the item, or the user would leave their own traces on it.
        SubscribeLocalEvent<EvidenceBagComponent, BeforeRangedInteractEvent>(OnBeforeInteract);
        SubscribeLocalEvent<EvidenceBagComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<EvidenceBagComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<EvidenceBagComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<EvidenceBagComponent, EntRemovedFromContainerMessage>(OnRemoved);
    }

    private void OnInit(Entity<EvidenceBagComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Contents = _container.EnsureContainer<ContainerSlot>(ent, EvidenceBagComponent.ContainerId);
    }

    private void OnBeforeInteract(Entity<EvidenceBagComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach
            || args.Target is not { } target
            || !TryComp<ItemComponent>(target, out var item)
            || Transform(target).Anchored
            || HasComp<EvidenceBagComponent>(target))
            return;

        // Bags go into boxes and backpacks like everything else, unless the user holds the thing to be packed.
        if (HasComp<StorageComponent>(target) && !_hands.IsHolding(args.User, target))
            return;

        args.Handled = true;

        // Nothing would let a player's mouse out of the bag.
        if (HasComp<MobStateComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("evidence-bag-creature"), ent, args.User);
            return;
        }

        if (ent.Comp.Contents.ContainedEntity != null)
        {
            _popup.PopupEntity(Loc.GetString("evidence-bag-full"), ent, args.User);
            return;
        }

        if (_item.GetItemSizeWeight(item.Size) > _item.GetItemSizeWeight(ent.Comp.MaxSize))
        {
            _popup.PopupEntity(Loc.GetString("evidence-bag-too-big", ("item", target)), ent, args.User);
            return;
        }

        if (_container.Insert(target, ent.Comp.Contents))
            _popup.PopupEntity(Loc.GetString("evidence-bag-packed", ("item", target)), ent, args.User);
    }

    private void OnUseInHand(Entity<EvidenceBagComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (ent.Comp.Contents.ContainedEntity is not { } item)
        {
            _popup.PopupEntity(Loc.GetString("evidence-bag-empty"), ent, args.User);
            return;
        }

        if (_container.Remove(item, ent.Comp.Contents))
            _hands.PickupOrDrop(args.User, item);
    }

    private void OnExamined(Entity<EvidenceBagComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Contents.ContainedEntity is { } item)
            args.PushMarkup(Loc.GetString("evidence-bag-examine", ("item", item)));
    }

    private void OnInserted(Entity<EvidenceBagComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == EvidenceBagComponent.ContainerId && TryComp<ItemComponent>(args.Entity, out var item))
            Update(ent, item.Size, true);
    }

    private void OnRemoved(Entity<EvidenceBagComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == EvidenceBagComponent.ContainerId && !TerminatingOrDeleted(ent))
            Update(ent, ent.Comp.EmptySize, false);
    }

    private void Update(Entity<EvidenceBagComponent> ent, ProtoId<ItemSizePrototype> size, bool full)
    {
        _item.SetSize(ent, size);
        _appearance.SetData(ent, EvidenceBagVisuals.Full, full);
    }
}
