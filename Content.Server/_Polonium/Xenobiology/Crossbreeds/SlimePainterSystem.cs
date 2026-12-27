using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Timing.Systems;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimePainterSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SlimePaintSystem _paint = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimePainterComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnAfterInteract(Entity<SlimePainterComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        // Nobody should be able to paint people, and their colours come from somewhere else anyway.
        if (HasComp<MobStateComponent>(target) || !HasComp<ItemComponent>(target) && !Transform(target).Anchored)
        {
            _popup.PopupEntity(Loc.GetString("slime-potion-invalid"), target, args.User);
            return;
        }

        args.Handled = true;
        if (!_useDelay.TryResetDelay(ent.Owner, true))
            return;

        if (TryComp<SlimeTintComponent>(target, out var tint) && tint.Color == ent.Comp.Color)
            _paint.Clean(target);
        else
            _paint.Paint(target, ent.Comp.Color);

        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} painted {ToPrettyString(target):target} with {ToPrettyString(ent):tool}");
    }
}
