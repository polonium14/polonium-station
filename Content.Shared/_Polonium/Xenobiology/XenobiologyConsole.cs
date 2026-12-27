using System.Numerics;
using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Xenobiology;

public sealed partial class XenobiologyGrabSlimeActionEvent : InstantActionEvent;

public sealed partial class XenobiologyReleaseSlimeActionEvent : InstantActionEvent;

public sealed partial class XenobiologyPlaceMonkeyActionEvent : InstantActionEvent;

public sealed partial class XenobiologyRecycleMonkeyActionEvent : InstantActionEvent;

public sealed partial class XenobiologyScanSlimeActionEvent : InstantActionEvent;

public sealed partial class XenobiologyApplyPotionActionEvent : InstantActionEvent;

public sealed partial class XenobiologyExitActionEvent : InstantActionEvent;

/// <summary>
/// Shows a tube moving something in or out of a console. Only for looks.
/// </summary>
[Serializable, NetSerializable]
public sealed class XenobiologyTubeEvent(NetCoordinates coordinates, NetEntity? cargo, bool sucking) : EntityEventArgs
{
    public readonly NetCoordinates Coordinates = coordinates;
    public readonly NetEntity? Cargo = cargo;
    public readonly bool Sucking = sucking;
}

/// <summary>
/// Someone looking at the pens through a xenobiology console, with what they need to know about its stock.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class XenobiologyOperatorComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField]
    public EntityUid Eye;

    [AutoNetworkedField]
    public EntityUid Console;

    [AutoNetworkedField]
    public int Slimes;

    [AutoNetworkedField]
    public int MaxSlimes;

    [AutoNetworkedField]
    public int MonkeyCubes;

    [AutoNetworkedField]
    public int Potions;
}

/// <summary>
/// The point an operator looks from. It cannot leave the surroundings of its console.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenobiologyEyeComponent : Component
{
    [AutoNetworkedField]
    public EntityCoordinates Origin;

    [AutoNetworkedField]
    public float Range;
}

/// <summary>
/// Keeps the eye on its leash on both sides, so that it does not jitter at the edge.
/// </summary>
public sealed partial class XenobiologyEyeSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenobiologyEyeComponent, MoveEvent>(OnMove);
    }

    private void OnMove(Entity<XenobiologyEyeComponent> ent, ref MoveEvent args)
    {
        var origin = ent.Comp.Origin;
        if (ent.Comp.Range <= 0f || TerminatingOrDeleted(ent) || TerminatingOrDeleted(origin.EntityId))
            return;

        // The client takes the eye off the map when it goes out of sight or is about to be deleted.
        if (!args.NewPosition.IsValid(EntityManager))
            return;

        var center = _transform.ToMapCoordinates(origin);
        var position = _transform.ToMapCoordinates(args.NewPosition);
        var offset = position.MapId == center.MapId ? position.Position - center.Position : Vector2.Zero;
        if (position.MapId == center.MapId && offset.LengthSquared() <= ent.Comp.Range * ent.Comp.Range)
            return;

        // Slightly inside the edge, so that the move this causes is not clamped again.
        var clamped = offset == Vector2.Zero ? offset : Vector2.Normalize(offset) * (ent.Comp.Range - 0.05f);
        _transform.SetMapCoordinates(ent, new MapCoordinates(center.Position + clamped, center.MapId));
    }
}
