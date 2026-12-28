using System.Linq;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// Handles which programs are on the PDA's home screen.
/// </summary>
public sealed partial class PdaHomeScreenSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;

    public override void Initialize()
    {
        base.Initialize();

        // The starting programs have to be there already.
        SubscribeLocalEvent<PdaHomeScreenComponent, MapInitEvent>(OnMapInit, after: [typeof(ContainerFillSystem)]);
        SubscribeLocalEvent<PdaHomeScreenComponent, PdaSetHomeAppMessage>(OnSetHomeApp);
    }

    private void OnMapInit(Entity<PdaHomeScreenComponent> ent, ref MapInitEvent args)
    {
        foreach (var program in _cartridgeLoader.GetDiskPrograms(ent))
        {
            if (Prototype(program)?.ID is { } id && !ent.Comp.Apps.Contains(id))
                ent.Comp.Apps.Add(id);
        }

        Dirty(ent);
    }

    private void OnSetHomeApp(Entity<PdaHomeScreenComponent> ent, ref PdaSetHomeAppMessage args)
    {
        // The program comes from the client, so it may be anything or not even exist.
        if (!TryGetEntity(args.Program, out var program)
            || !_cartridgeLoader.GetDiskPrograms(ent).Contains(program.Value)
            || Prototype(program.Value)?.ID is not { } id
            || ent.Comp.Apps.Contains(id) == args.OnHome)
            return;

        if (args.OnHome)
            ent.Comp.Apps.Add(id);
        else
            ent.Comp.Apps.Remove(id);

        Dirty(ent);
    }

    /// <summary>
    /// Fills the list with the installed programs that are on the home screen, in display order.
    /// </summary>
    public void GetHomePrograms(Entity<PdaHomeScreenComponent?> ent, List<EntityUid> programs)
    {
        programs.Clear();
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        var preinstalled = _cartridgeLoader.GetPreinstalledPrograms(ent);
        var removable = _cartridgeLoader.GetRemovablePrograms(ent);
        foreach (var app in ent.Comp.Apps)
        {
            if ((Find(preinstalled, app) ?? Find(removable, app)) is { } program)
                programs.Add(program);
        }
    }

    private EntityUid? Find(IReadOnlyList<EntityUid> programs, EntProtoId app)
    {
        foreach (var program in programs)
        {
            if (Prototype(program)?.ID == app.Id)
                return program;
        }

        return null;
    }
}
