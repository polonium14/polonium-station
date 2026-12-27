using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.EntityTable;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeProducerSystem : EntitySystem
{
    [Dependency] private EntityTableSystem _table = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private readonly List<Entity<SlimeProducerComponent>> _ready = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeProducerComponent, SolutionChangedEvent>(OnSolutionChanged);
        SubscribeLocalEvent<SlimeProducerComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _ready.Clear();
        var query = EntityQueryEnumerator<SlimeProducerComponent>();
        while (query.MoveNext(out var uid, out var producer))
        {
            if (producer.ReadyAt is { } ready && _timing.CurTime >= ready)
                _ready.Add((uid, producer));
        }

        foreach (var ent in _ready)
        {
            foreach (var product in _table.GetSpawns(ent.Comp.Table))
            {
                SpawnNextToOrDrop(product, ent);
            }

            _audio.PlayPvs(ent.Comp.Sound, ent);
            ent.Comp.ReadyAt = null;
            if (_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var solution, out _))
                TryStart(ent, solution.Value);
        }
    }

    private void OnSolutionChanged(Entity<SlimeProducerComponent> ent, ref SolutionChangedEvent args)
    {
        if (args.Solution.Comp.Id == ent.Comp.Solution)
            TryStart(ent, args.Solution);
    }

    private void TryStart(Entity<SlimeProducerComponent> ent, Entity<SolutionComponent> solution)
    {
        if (ent.Comp.ReadyAt != null
            || solution.Comp.Solution.GetTotalPrototypeQuantity(ent.Comp.Reagent) < ent.Comp.Cost)
        {
            return;
        }

        // Set first, because taking the reagent changes the solution again.
        ent.Comp.ReadyAt = _timing.CurTime + ent.Comp.Delay;
        _solution.RemoveReagent(solution, ent.Comp.Reagent, ent.Comp.Cost);
        _popup.PopupEntity(Loc.GetString("slime-producer-starts", ("cross", ent.Owner)), ent);
    }

    private void OnExamined(Entity<SlimeProducerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString(
            "slime-producer-examine",
            ("amount", ent.Comp.Cost),
            ("reagent", _prototype.Index(ent.Comp.Reagent).LocalizedName)));
    }
}
