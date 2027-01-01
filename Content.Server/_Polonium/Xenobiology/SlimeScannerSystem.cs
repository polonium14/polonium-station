using Content.Shared._Polonium.Xenobiology;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Xenobiology;

public sealed partial class SlimeScannerSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeScannerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SlimeScannerComponent, SlimeScannerDoAfterEvent>(OnDoAfter);
    }

    private void OnAfterInteract(Entity<SlimeScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!HasComp<XenoSlimeComponent>(target) && !HasComp<SlimeExtractComponent>(target))
            return;

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            args.User,
            ent.Comp.Delay,
            new SlimeScannerDoAfterEvent(),
            ent,
            target,
            ent)
        {
            NeedHand = true,
        });
    }

    private void OnDoAfter(Entity<SlimeScannerComponent> ent, ref SlimeScannerDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target)
            return;

        args.Handled = true;
        if (TryComp<XenoSlimeComponent>(target, out var slime))
        {
            _ui.SetUiState(ent.Owner, SlimeScannerUiKey.Key, _slime.GetScannerState((target, slime)));
        }
        else if (TryComp<SlimeExtractComponent>(target, out var extract))
        {
            _ui.SetUiState(
                ent.Owner,
                SlimeScannerUiKey.Key,
                new SlimeScannerExtractState(Name(target), extract.Uses, extract.Reactions));
        }
        else
        {
            return;
        }

        _audio.PlayPvs(ent.Comp.Sound, ent);
        _ui.TryOpenUi(ent.Owner, SlimeScannerUiKey.Key, args.User);
    }
}
