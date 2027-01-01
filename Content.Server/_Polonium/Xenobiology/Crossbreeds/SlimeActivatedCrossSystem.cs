using Content.Shared.Administration.Logs;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.Interaction.Events;
using Content.Shared.Jittering;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeActivatedCrossSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    private readonly List<Entity<SlimeActivatedCrossComponent, SlimeActivatingCrossComponent>> _finished = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeActivatedCrossComponent, UseInHandEvent>(OnUseInHand);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _finished.Clear();
        var query = EntityQueryEnumerator<SlimeActivatedCrossComponent, SlimeActivatingCrossComponent>();
        while (query.MoveNext(out var uid, out var cross, out var activating))
        {
            if (_timing.CurTime >= activating.EndsAt)
                _finished.Add((uid, cross, activating));
        }

        foreach (var ent in _finished)
        {
            if (!TerminatingOrDeleted(ent))
                Finish(ent);
        }
    }

    private void OnUseInHand(Entity<SlimeActivatedCrossComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || HasComp<SlimeActivatingCrossComponent>(ent))
            return;

        args.Handled = true;
        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var solution, out var contents)
            || contents.GetTotalPrototypeQuantity(ent.Comp.Reagent) < ent.Comp.Amount)
        {
            var reagent = _prototype.Index(ent.Comp.Reagent).LocalizedName;
            _popup.PopupEntity(Loc.GetString("slime-cross-needs-reagent", ("amount", ent.Comp.Amount), ("reagent", reagent)), ent, args.User);
            return;
        }

        if (ent.Comp.Slimes > 0 && !_slime.HasRoomFor(ent.Comp.Slimes))
        {
            _popup.PopupEntity(Loc.GetString("slime-extract-no-room"), ent, args.User);
            return;
        }

        _solution.RemoveReagent(solution.Value, ent.Comp.Reagent, ent.Comp.Amount);
        var activating = AddComp<SlimeActivatingCrossComponent>(ent);
        activating.User = args.User;
        activating.EndsAt = _timing.CurTime + ent.Comp.Delay;

        _popup.PopupEntity(Loc.GetString("slime-cross-activated", ("cross", ent.Owner)), ent, PopupType.Medium);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} activated {ToPrettyString(ent):entity} at {Transform(ent).Coordinates:coordinates}");
        if (ent.Comp.Delay > TimeSpan.Zero)
            _jitter.AddJitter(ent);
    }

    private void Finish(Entity<SlimeActivatedCrossComponent, SlimeActivatingCrossComponent> ent)
    {
        RemComp<SlimeActivatingCrossComponent>(ent);
        EntityUid? user = TerminatingOrDeleted(ent.Comp2.User) ? null : ent.Comp2.User;

        _effects.ApplyEffects(ent, ent.Comp1.Effects, 1f, user);
        if (user != null)
            _effects.ApplyEffects(user.Value, ent.Comp1.UserEffects, 1f, user);

        QueueDel(ent);
    }
}
