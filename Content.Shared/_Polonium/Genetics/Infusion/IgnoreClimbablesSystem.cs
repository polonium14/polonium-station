using Content.Shared.Climbing.Components;
using Robust.Shared.Physics.Events;

namespace Content.Shared._Polonium.Genetics.Infusion;

public sealed partial class IgnoreClimbablesSystem : EntitySystem
{
    [Dependency] private EntityQuery<ClimbableComponent> _query = default!;

    [SubscribeLocalEvent]
    private void OnPreventCollide(Entity<IgnoreClimbablesComponent> ent, ref PreventCollideEvent args)
    {
        args.Cancelled |= _query.HasComp(args.OtherEntity);
    }
}
