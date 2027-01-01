namespace Content.Shared.Spider;

public abstract partial class SharedSpiderSystem
{
    // the webbing mutation can be removed, so the action has to go away with the component
    [SubscribeLocalEvent]
    private void OnShutdown(Entity<SpiderComponent> ent, ref ComponentShutdown args)
    {
        _action.RemoveAction(ent.Owner, ent.Comp.Action);
    }
}
