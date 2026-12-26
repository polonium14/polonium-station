using Content.Server.Popups;
using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids;
using Content.Shared.Forensics.Components;
using Content.Shared.Interaction;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Voidwalker;

/// <summary>
/// Cleaning up nebulae: with a wet mop, soap or a spray.
/// </summary>
public sealed partial class NebulaVomitSystem : EntitySystem
{
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private static readonly ProtoId<ReagentPrototype> Water = "Water";
    private static readonly ProtoId<ReagentPrototype> SpaceCleaner = "SpaceCleaner";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NebulaVomitComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<NebulaVomitComponent, ReactionEntityEvent>(OnReaction);
        SubscribeLocalEvent<NebulaVomitComponent, NebulaCleanDoAfterEvent>(OnCleaned);
    }

    private void OnInteractUsing(Entity<NebulaVomitComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (TryComp<AbsorbentComponent>(args.Used, out var mop))
        {
            args.Handled = true;
            if (!_solution.TryGetSolution(args.Used, mop.SolutionName, out _, out var solution)
                || solution.GetTotalPrototypeQuantity(Water, SpaceCleaner) <= FixedPoint2.Zero)
            {
                _popup.PopupEntity(Loc.GetString("nebula-vomit-dry-mop"), ent, args.User);
                return;
            }

            StartCleaning(ent, args.User, args.Used, ent.Comp.MopTime);
        }
        else if (TryComp<CleansForensicsComponent>(args.Used, out var soap))
        {
            args.Handled = StartCleaning(ent, args.User, args.Used, soap.CleanDelay);
        }
    }

    private void OnReaction(Entity<NebulaVomitComponent> ent, ref ReactionEntityEvent args)
    {
        if (args.Method == ReactionMethod.Touch && (args.Reagent.ID == Water || args.Reagent.ID == SpaceCleaner))
            QueueDel(ent);
    }

    private bool StartCleaning(Entity<NebulaVomitComponent> ent, EntityUid user, EntityUid used, TimeSpan time)
    {
        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, time, new NebulaCleanDoAfterEvent(), ent, ent, used)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
        });

        if (started)
            _popup.PopupEntity(Loc.GetString("nebula-vomit-cleaning"), ent, user);

        return started;
    }

    private void OnCleaned(Entity<NebulaVomitComponent> ent, ref NebulaCleanDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        QueueDel(ent);
    }
}
