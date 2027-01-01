using Content.Shared.Actions.Events;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Pointing;
using Content.Shared.Power.Components;
using Robust.Shared.Map.Components;

namespace Content.Shared._Polonium.PulseDemon;

public abstract partial class SharedPulseDemonSystem : EntitySystem
{
    [Dependency] protected SharedMapSystem Map = default!;
    [Dependency] protected TurfSystem Turf = default!;

    [Dependency] protected EntityQuery<CableComponent> CableQuery = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PulseDemonComponent, InteractionAttemptEvent>(OnInteractionAttempt);
        SubscribeLocalEvent<PulseDemonComponent, PointAttemptEvent>(OnPointAttempt);
        SubscribeLocalEvent<PulseDemonActionComponent, ActionAttemptEvent>(OnActionAttempt);
    }

    /// <summary>
    /// Whether the demon can use this machine through the APC it is in.
    /// The client doesn't know which APC powers what, so there it is always false and nothing is predicted.
    /// </summary>
    public virtual bool IsControlled(Entity<PulseDemonComponent> ent, EntityUid target)
    {
        return false;
    }

    /// <summary>
    /// Whether there is any power cable on a tile.
    /// </summary>
    public bool HasCable(Entity<MapGridComponent> grid, Vector2i tile)
    {
        var anchored = Map.GetAnchoredEntitiesEnumerator(grid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (CableQuery.HasComp(uid))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the demon can move onto a tile. Cables lead it even through walls, but without them it needs a clear way and a floor.
    /// </summary>
    public bool CanEnter(Entity<PulseDemonComponent> ent, Entity<MapGridComponent> grid, Vector2i tile)
    {
        if (HasCable(grid, tile))
            return true;

        return ent.Comp.SelfSustaining
            && Map.TryGetTileRef(grid, grid, tile, out var tileRef)
            && !Turf.IsSpace(tileRef)
            && !Turf.IsTileBlocked(tileRef, CollisionGroup.Impassable);
    }

    private void OnInteractionAttempt(Entity<PulseDemonComponent> ent, ref InteractionAttemptEvent args)
    {
        if (args.Target is { } target && target != ent.Owner && !IsControlled(ent, target))
            args.Cancelled = true;
    }

    private void OnPointAttempt(Entity<PulseDemonComponent> ent, ref PointAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnActionAttempt(Entity<PulseDemonActionComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled || !TryComp<PulseDemonComponent>(args.User, out var demon))
            return;

        if (demon.Charge < ent.Comp.Cost)
        {
            args.Cancelled = true;
            args.Reason = Loc.GetString("pulse-demon-needs-charge", ("amount", ent.Comp.Cost / 1000f));
        }
        else if (ent.Comp.NeedsHijackedApc && !demon.InHijackedApc)
        {
            args.Cancelled = true;
            args.Reason = Loc.GetString("pulse-demon-needs-apc");
        }
    }
}
