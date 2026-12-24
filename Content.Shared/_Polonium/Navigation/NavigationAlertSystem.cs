using Content.Shared.Alert;

namespace Content.Shared._Polonium.Navigation;

public sealed partial class NavigationAlertSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NavigationAlertComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<NavigationAlertComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<NavigationAlertComponent> ent, ref ComponentStartup args)
    {
        _alerts.ShowAlert(ent.Owner, ent.Comp.Alert);
    }

    private void OnShutdown(Entity<NavigationAlertComponent> ent, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(ent.Owner, ent.Comp.Alert);
    }
}
