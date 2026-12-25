using Content.Shared._Polonium.Modules.Components.Modules;
using Content.Shared._Polonium.Modules.Events;
using Content.Shared.Clothing;

namespace Content.Shared._Polonium.Modules.Modules;

public sealed partial class ToggleableComponentUserModuleSystem : EntitySystem
{
    [Dependency] private SharedModuleSystem _module = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ToggleableComponentUserModuleComponent, ModuleEnabledEvent>(OnEnabled);
        SubscribeLocalEvent<ToggleableComponentUserModuleComponent, ModuleDisabledEvent>(OnDisabled);
        SubscribeLocalEvent<ToggleableComponentUserModuleComponent, ModuleRelayedEvent<ClothingGotUnequippedEvent>>(OnUnequipped);
    }

    private void OnEnabled(Entity<ToggleableComponentUserModuleComponent> ent, ref ModuleEnabledEvent args)
    {
        if (!_module.TryGetContainerUser(args.Container, out var user))
            return;

        EntityManager.AddComponents(user.Value, ent.Comp.Components);
    }

    private void OnDisabled(Entity<ToggleableComponentUserModuleComponent> ent, ref ModuleDisabledEvent args)
    {
        if (!_module.TryGetContainerUser(args.Container, out var user))
            return;

        EntityManager.RemoveComponents(user.Value, ent.Comp.Components);
    }

    private void OnUnequipped(Entity<ToggleableComponentUserModuleComponent> ent, ref ModuleRelayedEvent<ClothingGotUnequippedEvent> args)
    {
        // The module is only disabled once the suit unseals, and by then the suit has no user.
        EntityManager.RemoveComponents(args.Args.Wearer, ent.Comp.Components);
    }
}
