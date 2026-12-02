using Content.Shared.Construction.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Sticky.Components;
using Content.Shared.Whitelist;

namespace Content.Shared._Polonium.Salvage;

public sealed partial class MooringBuoySystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    private static readonly LocId NotMagnetObject = "mooring-buoy-not-magnet-object";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MooringBuoyComponent, AnchorAttemptEvent>(OnAnchorAttempt);
        SubscribeLocalEvent<MooringBuoyComponent, InteractUsingEvent>(OnInteractUsing, after: [typeof(ItemSlotsSystem)]);
    }

    private void OnInteractUsing(Entity<MooringBuoyComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled ||
            !HasComp<StickyComponent>(args.Used) ||
            !_itemSlots.TryGetSlot(ent.Owner, ent.Comp.ChargeSlot, out var slot) ||
            _whitelist.IsWhitelistFail(slot.Whitelist, args.Used))
        {
            return;
        }

        args.Handled = true;
    }

    private void OnAnchorAttempt(Entity<MooringBuoyComponent> ent, ref AnchorAttemptEvent args)
    {
        if (args.Cancelled || HasComp<MagnetObjectComponent>(Transform(ent).GridUid))
            return;

        args.FailMessage = NotMagnetObject;
        args.Cancel();
    }
}
