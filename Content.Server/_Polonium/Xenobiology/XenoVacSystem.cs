using System.Diagnostics.CodeAnalysis;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server._Polonium.Xenobiology;

public sealed partial class XenoVacSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private XenoSlimeLatchSystem _latch = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoVacTankComponent, ComponentInit>(OnTankInit);
        SubscribeLocalEvent<XenoVacTankComponent, ExaminedEvent>(OnTankExamined);
        SubscribeLocalEvent<XenoVacTankComponent, DestructionEventArgs>(OnTankDestroyed);
        SubscribeLocalEvent<XenoVacTankComponent, EntRemovedFromContainerMessage>(OnReleased);
        SubscribeLocalEvent<XenoVacNozzleComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnTankInit(Entity<XenoVacTankComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, XenoVacTankComponent.ContainerId);
    }

    private void OnTankExamined(Entity<XenoVacTankComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
        {
            args.PushMarkup(Loc.GetString(
                "xeno-vac-examine",
                ("count", GetTank(ent).Count),
                ("max", ent.Comp.Capacity)));
        }
    }

    private void OnTankDestroyed(Entity<XenoVacTankComponent> ent, ref DestructionEventArgs args)
    {
        _container.EmptyContainer(GetTank(ent), true);
    }

    private void OnReleased(Entity<XenoVacTankComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == XenoVacTankComponent.ContainerId && !TerminatingOrDeleted(args.Entity))
            _latch.SetThinking(args.Entity, true);
    }

    private void OnAfterInteract(Entity<XenoVacNozzleComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || _useDelay.IsDelayed(ent.Owner))
            return;

        if (args.Target is { } target && HasComp<XenoSlimeComponent>(target))
        {
            args.Handled = true;
            if (TryGetTank(args.User, ent, out var tank))
                Suck(ent, tank.Value, target, args.User);
        }
        else if (args.Target == null && TryGetTank(args.User, ent, out var tank))
        {
            args.Handled = true;
            Release(ent, tank.Value, args.ClickLocation, args.User);
        }

        if (args.Handled)
            _useDelay.TryResetDelay(ent.Owner);
    }

    private void Suck(
        Entity<XenoVacNozzleComponent> ent,
        Entity<XenoVacTankComponent> tank,
        EntityUid target,
        EntityUid user)
    {
        if (HasComp<ActorComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("xeno-vac-invalid"), ent, user);
            return;
        }

        var container = GetTank(tank);
        if (container.Count >= tank.Comp.Capacity)
        {
            _popup.PopupEntity(Loc.GetString("xeno-vac-full"), ent, user);
            return;
        }

        if (!_container.Insert(target, container))
        {
            _popup.PopupEntity(Loc.GetString("xeno-vac-invalid"), ent, user);
            return;
        }

        _latch.SetThinking(target, false);
        _audio.PlayPvs(ent.Comp.SuctionSound, user);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} sucked {ToPrettyString(target):target} into {ToPrettyString(tank):tool}");
    }

    private void Release(
        Entity<XenoVacNozzleComponent> ent,
        Entity<XenoVacTankComponent> tank,
        EntityCoordinates where,
        EntityUid user)
    {
        var container = GetTank(tank);
        if (container.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("xeno-vac-empty"), ent, user);
            return;
        }

        var from = Transform(user).Coordinates;
        foreach (var slime in _container.EmptyContainer(container, true, from))
        {
            _throwing.TryThrow(slime, where, user: user);
            _stun.TryUpdateStunDuration(slime, ent.Comp.ReleaseStun);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} released {ToPrettyString(slime):target} from {ToPrettyString(tank):tool}");
        }

        _audio.PlayPvs(ent.Comp.ReleaseSound, user);
    }

    private BaseContainer GetTank(EntityUid tank)
    {
        return _container.GetContainer(tank, XenoVacTankComponent.ContainerId);
    }

    /// <summary>
    /// Finds the tank in the hands or on the back of whoever uses the nozzle.
    /// </summary>
    private bool TryGetTank(EntityUid user, EntityUid nozzle, [NotNullWhen(true)] out Entity<XenoVacTankComponent>? tank)
    {
        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (!TryComp<XenoVacTankComponent>(held, out var comp))
                continue;

            tank = (held, comp);
            return true;
        }

        var slots = _inventory.GetSlotEnumerator(user, SlotFlags.WITHOUT_POCKET);
        while (slots.NextItem(out var item))
        {
            if (!TryComp<XenoVacTankComponent>(item, out var comp))
                continue;

            tank = (item, comp);
            return true;
        }

        _popup.PopupEntity(Loc.GetString("xeno-vac-no-tank"), nozzle, user);
        tank = null;
        return false;
    }
}
