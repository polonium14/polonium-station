using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Jittering;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Slime extracts reacting to the reagents injected into them.
/// </summary>
public sealed partial class SlimeExtractSystem : EntitySystem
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

    private readonly List<Entity<SlimeExtractReactingComponent>> _finished = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeExtractComponent, SolutionChangedEvent>(OnSolutionChanged);
        SubscribeLocalEvent<SlimeExtractComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _finished.Clear();
        var query = EntityQueryEnumerator<SlimeExtractReactingComponent>();
        while (query.MoveNext(out var uid, out var reacting))
        {
            if (_timing.CurTime >= reacting.EndsAt)
                _finished.Add((uid, reacting));
        }

        foreach (var ent in _finished)
        {
            if (!TerminatingOrDeleted(ent))
                Finish(ent);
        }
    }

    private void OnExamined(Entity<SlimeExtractComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("slime-extract-examine", ("uses", ent.Comp.Uses)));
    }

    private void OnSolutionChanged(Entity<SlimeExtractComponent> ent, ref SolutionChangedEvent args)
    {
        if (args.Solution.Comp.Id != ent.Comp.Solution || HasComp<SlimeExtractReactingComponent>(ent))
            return;

        var solution = args.Solution.Comp.Solution;
        if (ent.Comp.Uses <= 0)
        {
            // A spent extract is only a container for what it has made.
            if (solution.Volume <= FixedPoint2.Zero)
                QueueDel(ent);
            return;
        }

        foreach (var id in ent.Comp.Reactions)
        {
            var reaction = _prototype.Index(id);
            if (GetHelpings(solution, reaction) is not { } helpings)
                continue;

            if (!CheckRoom(ent, reaction))
                return;

            Start(ent, reaction, helpings);

            // Blood remembers whose it was, so one reagent can come in several entries.
            var contents = solution.Contents;
            for (var i = contents.Count - 1; i >= 0; i--)
            {
                if (reaction.Reagents.ContainsKey(contents[i].Reagent.Prototype))
                    _solution.RemoveReagent(args.Solution, contents[i]);
            }

            return;
        }
    }

    private bool CheckRoom(Entity<SlimeExtractComponent> ent, SlimeReactionPrototype reaction)
    {
        if (reaction.Slimes == 0 || _slime.HasRoomFor(reaction.Slimes + CountComingSlimes()))
            return true;

        _popup.PopupEntity(Loc.GetString("slime-extract-no-room"), ent, PopupType.Medium);
        return false;
    }

    /// <summary>
    /// Starts a reaction of the extract without any reagents.
    /// </summary>
    public bool TryActivate(Entity<SlimeExtractComponent> ent, ProtoId<SlimeReactionPrototype> id)
    {
        if (ent.Comp.Uses <= 0 || !ent.Comp.Reactions.Contains(id) || HasComp<SlimeExtractReactingComponent>(ent))
            return false;

        var reaction = _prototype.Index(id);
        if (!CheckRoom(ent, reaction))
            return false;

        Start(ent, reaction, 1f);
        return true;
    }

    /// <summary>
    /// Counts the slimes that reactions already under way are going to make.
    /// </summary>
    private int CountComingSlimes()
    {
        var count = 0;
        var query = EntityQueryEnumerator<SlimeExtractReactingComponent>();
        while (query.MoveNext(out _, out var reacting))
        {
            count += _prototype.Index(reacting.Reaction).Slimes;
        }

        return count;
    }

    /// <summary>
    /// How many times over there is enough of every reagent, or null if something is missing.
    /// </summary>
    private float? GetHelpings(Solution solution, SlimeReactionPrototype reaction)
    {
        var helpings = float.MaxValue;
        foreach (var (reagent, needed) in reaction.Reagents)
        {
            var amount = solution.GetTotalPrototypeQuantity(reagent);
            if (amount < needed)
                return null;

            helpings = MathF.Min(helpings, amount.Float() / needed.Float());
        }

        return helpings;
    }

    private void Start(
        Entity<SlimeExtractComponent> ent,
        SlimeReactionPrototype reaction,
        float helpings)
    {
        // Set first, because using up the reagents changes the solution again.
        var reacting = AddComp<SlimeExtractReactingComponent>(ent);
        reacting.Reaction = reaction.ID;
        reacting.Helpings = helpings;
        reacting.EndsAt = _timing.CurTime + reaction.Delay;

        ent.Comp.Uses--;
        Dirty(ent);

        _popup.PopupEntity(Loc.GetString(reaction.Popup), ent, PopupType.Medium);
        _audio.PlayPvs(reaction.Sound, ent);
        _adminLog.Add(LogType.ChemicalReaction, LogImpact.Medium, $"{ToPrettyString(ent):entity} started the slime reaction {reaction.ID} at {Transform(ent).Coordinates:coordinates}");

        if (reaction.Delay > TimeSpan.Zero)
            _jitter.AddJitter(ent);
    }

    private void Finish(Entity<SlimeExtractReactingComponent> ent)
    {
        var reaction = _prototype.Index(ent.Comp.Reaction);
        foreach (var effect in reaction.Effects)
        {
            var scale = effect.Scale + effect.ScalePerExtra * (ent.Comp.Helpings - 1f);
            _effects.ApplyEffect(ent, effect.Effect, scale);
            if (TerminatingOrDeleted(ent))
                return;
        }

        RemComp<JitteringComponent>(ent);
        RemComp<SlimeExtractReactingComponent>(ent);

        if (!TryComp<SlimeExtractComponent>(ent, out var extract) || extract.Uses > 0)
            return;

        if (!_solution.TryGetSolution(ent.Owner, extract.Solution, out _, out var solution)
            || solution.Volume <= FixedPoint2.Zero)
        {
            QueueDel(ent);
        }
    }

    /// <summary>
    /// Lets the extract react more times.
    /// </summary>
    public void AddUses(Entity<SlimeExtractComponent> ent, int uses)
    {
        ent.Comp.Uses += uses;
        Dirty(ent);
    }
}
