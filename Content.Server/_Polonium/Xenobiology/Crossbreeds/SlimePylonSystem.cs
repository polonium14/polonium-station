using Content.Shared.EntityEffects;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimePylonSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    private readonly List<Entity<SlimePylonComponent>> _due = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimePylonComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<SlimePylonComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextEffects = _timing.CurTime + ent.Comp.Interval;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _due.Clear();
        var query = EntityQueryEnumerator<SlimePylonComponent>();
        while (query.MoveNext(out var uid, out var pylon))
        {
            if (_timing.CurTime >= pylon.NextEffects)
                _due.Add((uid, pylon));
        }

        foreach (var ent in _due)
        {
            if (TerminatingOrDeleted(ent))
                continue;

            ent.Comp.NextEffects = _timing.CurTime + ent.Comp.Interval;
            _effects.ApplyEffects(ent, ent.Comp.Effects);
            if (ent.Comp.Uses != null && --ent.Comp.Uses <= 0)
                QueueDel(ent);
        }
    }
}
