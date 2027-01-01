using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Timing.Systems;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeConsumingSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeConsumingComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SlimeConsumingComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SlimeCookieComponent, IngestedEvent>(OnIngested);
    }

    private void OnInteractUsing(Entity<SlimeConsumingComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !TryComp<EdibleComponent>(args.Used, out var edible)
            || edible.Edible != IngestionSystem.Food
            || HasComp<MobStateComponent>(args.Used)
            || !_solution.TryGetSolution(args.Used, edible.Solution, out _, out var solution))
        {
            return;
        }

        args.Handled = true;
        if (_useDelay.IsDelayed(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("slime-cross-resting", ("cross", ent.Owner)), ent, args.User);
            return;
        }

        // Its own cookies would keep it going forever, and somebody could still come back to a brain.
        var nutrients = solution.GetTotalPrototypeQuantity(ent.Comp.Nutrients);
        if (nutrients <= FixedPoint2.Zero
            || HasComp<SlimeCookieComponent>(args.Used)
            || HasComp<StackComponent>(args.Used)
            || HasComp<BrainComponent>(args.Used))
        {
            _popup.PopupEntity(Loc.GetString("slime-consuming-refuses", ("cross", ent.Owner)), ent, args.User);
            return;
        }

        QueueDel(args.Used);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        ent.Comp.Eaten += nutrients;
        if (ent.Comp.Eaten < ent.Comp.Cost)
        {
            _popup.PopupEntity(Loc.GetString("slime-consuming-eats", ("cross", ent.Owner)), ent, args.User);
            return;
        }

        ent.Comp.Eaten = FixedPoint2.Zero;
        _useDelay.TryResetDelay(ent.Owner);
        for (var i = 0; i < ent.Comp.Count; i++)
        {
            SpawnNextToOrDrop(ent.Comp.Cookie, ent);
        }

        _popup.PopupEntity(Loc.GetString("slime-consuming-cookies", ("cross", ent.Owner)), ent);
    }

    private void OnExamined(Entity<SlimeConsumingComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("slime-consuming-examine", ("eaten", ent.Comp.Eaten), ("cost", ent.Comp.Cost)));
    }

    private void OnIngested(Entity<SlimeCookieComponent> ent, ref IngestedEvent args)
    {
        if (ent.Comp.Bitten)
            return;

        ent.Comp.Bitten = true;
        _effects.ApplyEffects(args.Target, ent.Comp.Effects, 1f, args.Target);
    }
}
