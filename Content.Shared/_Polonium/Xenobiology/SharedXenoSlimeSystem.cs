using Content.Shared.Movement.Events;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// The part of a slime's life that its own client has to predict.
/// </summary>
public abstract partial class SharedXenoSlimeSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoSlimeComponent, UpdateCanMoveEvent>(OnUpdateCanMove);
    }

    private void OnUpdateCanMove(Entity<XenoSlimeComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.Victim != null)
            args.Cancel();
    }
}
