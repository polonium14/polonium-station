using Content.Shared.Access.Systems;
using Content.Shared.Movement.Pulling.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Restaurant;

/// <summary>
/// The predicted part of venues for robot tourists: only the staff may pull the guests around.
/// </summary>
public abstract partial class SharedRestaurantSystem : EntitySystem
{
    [Dependency] protected AccessReaderSystem AccessReader = default!;
    [Dependency] protected IPrototypeManager Proto = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RestaurantCustomerComponent, PullAttemptEvent>(OnPullAttempt);
    }

    /// <summary>
    /// Name of an ordered dish, item or drink.
    /// </summary>
    public string GetOrderName(ProtoId<RestaurantOrderPrototype> order, EntProtoId? item)
    {
        if (item != null)
            return Proto.TryIndex(item, out var itemProto) ? itemProto.Name : item.Value.Id;

        return Proto.TryIndex(Proto.Index(order).Reagent, out var reagent) ? reagent.LocalizedName : string.Empty;
    }

    private void OnPullAttempt(Entity<RestaurantCustomerComponent> ent, ref PullAttemptEvent args)
    {
        if (args.Cancelled || args.PulledUid != ent.Owner)
            return;

        var friendly = ent.Comp.Portal is { } portal && Exists(portal) && AccessReader.IsAllowed(args.PullerUid, portal);
        if (!friendly)
            args.Cancelled = true;

        OnPulled(ent, args.PullerUid, friendly);
    }

    /// <summary>
    /// Lets the server have the guest say something about being pulled.
    /// </summary>
    protected virtual void OnPulled(Entity<RestaurantCustomerComponent> ent, EntityUid puller, bool friendly) { }
}
