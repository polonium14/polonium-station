using Content.Shared.Alert;

namespace Content.Shared._Polonium.Infiltrator;

public sealed partial class InfiltratorLocatorAlertSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorLocatorComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<InfiltratorLocatorComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<InfiltratorLocatorComponent> ent, ref ComponentStartup args)
    {
        _alerts.ShowAlert(ent.Owner, ent.Comp.Alert);
    }

    private void OnShutdown(Entity<InfiltratorLocatorComponent> ent, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(ent.Owner, ent.Comp.Alert);
    }
}
