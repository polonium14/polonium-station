using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Horror;

/// <summary>
/// How fast a horror crawls: slower when it lies low, and very slowly under a closed door,
/// which like any small creature it fits under unless the door is welded.
/// </summary>
public sealed partial class HorrorCrawlSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedMapSystem _map = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EldritchHorrorComponent, MoveEvent>(OnMove);
        SubscribeLocalEvent<EldritchHorrorComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<EldritchHorrorComponent, RefreshFrictionModifiersEvent>(OnRefreshFriction);
    }

    private void OnMove(Entity<EldritchHorrorComponent> ent, ref MoveEvent args)
    {
        if (_timing.ApplyingState)
            return;

        var under = IsUnderDoor(args.Component);
        if (under == ent.Comp.UnderDoor)
            return;

        ent.Comp.UnderDoor = under;
        Dirty(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
        _speed.RefreshFrictionModifiers(ent.Owner);
    }

    private void OnRefreshSpeed(Entity<EldritchHorrorComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.UnderDoor)
            args.ModifySpeed(ent.Comp.DoorSpeed);
        else if (ent.Comp.Hiding)
            args.ModifySpeed(ent.Comp.HidingSpeed);
    }

    private void OnRefreshFriction(Entity<EldritchHorrorComponent> ent, ref RefreshFrictionModifiersEvent args)
    {
        if (ent.Comp.UnderDoor)
            args.ModifyFriction(ent.Comp.DoorFriction);
    }

    private bool IsUnderDoor(TransformComponent xform)
    {
        if (xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var comp))
            return false;

        foreach (var uid in _map.GetAnchoredEntities(grid, comp, xform.Coordinates))
        {
            // Curtains are doors too, but nobody has to squeeze under one.
            if (HasComp<DoorComponent>(uid)
                && TryComp<PhysicsComponent>(uid, out var body)
                && body.CanCollide
                && (body.CollisionLayer & (int) CollisionGroup.MidImpassable) != 0)
                return true;
        }

        return false;
    }
}
