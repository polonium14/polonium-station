using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeCaptureDeviceSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private XenoSlimeLatchSystem _latch = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, SlimeCrossDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, ContainerRelayMovementEntityEvent>(OnRelayMovement);
        SubscribeLocalEvent<SlimeCaptureDeviceComponent, EntityTerminatingEvent>(OnTerminating);
    }

    private void OnInit(Entity<SlimeCaptureDeviceComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<ContainerSlot>(ent, SlimeCaptureDeviceComponent.CreatureContainer);
    }

    private ContainerSlot GetSlot(EntityUid uid)
    {
        return (ContainerSlot) _container.GetContainer(uid, SlimeCaptureDeviceComponent.CreatureContainer);
    }

    private bool CanCapture(EntityUid target)
    {
        return HasComp<MobStateComponent>(target)
            && !HasComp<HumanoidProfileComponent>(target)
            && !HasComp<BorgChassisComponent>(target)
            && !_mind.TryGetMind(target, out _, out _)
            && !_container.IsEntityInContainer(target);
    }

    private void OnAfterInteract(Entity<SlimeCaptureDeviceComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<MobStateComponent>(target))
            return;

        args.Handled = true;
        if (GetSlot(ent).ContainedEntity != null || !CanCapture(target))
        {
            _popup.PopupEntity(Loc.GetString("slime-capture-invalid"), target, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new SlimeCrossDoAfterEvent(), ent, target, ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnDoAfter(Entity<SlimeCaptureDeviceComponent> ent, ref SlimeCrossDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || TerminatingOrDeleted(target) || !CanCapture(target))
            return;

        args.Handled = true;
        if (!_container.Insert(target, GetSlot(ent)))
            return;

        _latch.SetThinking(target, false);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} captured {ToPrettyString(target):target} with {ToPrettyString(ent):tool}");
    }

    private void OnUseInHand(Entity<SlimeCaptureDeviceComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || GetSlot(ent).ContainedEntity is not { } creature)
            return;

        args.Handled = true;
        Release(ent);
        _transform.DropNextTo(creature, args.User);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} released {ToPrettyString(creature):target} from {ToPrettyString(ent):tool}");
    }

    private void Release(Entity<SlimeCaptureDeviceComponent> ent)
    {
        var slot = GetSlot(ent);
        if (slot.ContainedEntity is not { } creature)
            return;

        _container.Remove(creature, slot, force: true);
        _latch.SetThinking(creature, true);
    }

    // Only players try to walk out, and a ghost can take the creature over while it is inside.
    private void OnRelayMovement(Entity<SlimeCaptureDeviceComponent> ent, ref ContainerRelayMovementEntityEvent args)
    {
        Release(ent);
        _transform.AttachToGridOrMap(args.Entity);
    }

    private void OnExamined(Entity<SlimeCaptureDeviceComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(GetSlot(ent).ContainedEntity is { } creature
            ? Loc.GetString("slime-capture-examine-full", ("creature", Identity.Entity(creature, EntityManager)))
            : Loc.GetString("slime-capture-examine-empty"));
    }

    private void OnTerminating(Entity<SlimeCaptureDeviceComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!TerminatingOrDeleted(Transform(ent).ParentUid))
            Release(ent);
    }
}
