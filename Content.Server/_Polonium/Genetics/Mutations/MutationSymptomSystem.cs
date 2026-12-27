using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Bed.Sleep;
using Content.Shared.Flash;
using Content.Shared.Gravity;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Mutations;

public sealed partial class MutationSymptomSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<MutationSymptomComponent, MutationComponent>();
        while (query.MoveNext(out var uid, out var comp, out var mutation))
        {
            if (now < comp.NextRoll)
                continue;

            comp.NextRoll = now + comp.Interval;
            if (mutation.Target is { } target && _random.Prob(comp.Chance))
                TryTrigger((uid, comp), target);
        }
    }

    [SubscribeLocalEvent]
    private void OnFlashed(Entity<MutationSymptomComponent> ent, ref AfterFlashedEvent args)
    {
        // the event is also raised on whoever used the flash
        if (ent.Comp.FlashChance <= 0f || !TryComp<MutationComponent>(ent, out var mutation) || mutation.Target != args.Target)
            return;

        if (_random.Prob(ent.Comp.FlashChance))
            TryTrigger(ent, args.Target);
    }

    private void TryTrigger(Entity<MutationSymptomComponent> ent, EntityUid target)
    {
        if (_mob.IsDead(target) || ent.Comp.RequireAwake && (!_mob.IsAlive(target) || HasComp<SleepingComponent>(target)))
            return;

        if (ent.Comp.RequireMoving && (!TryComp<InputMoverComponent>(target, out var mover) || !mover.HasDirectionalMovement || _gravity.IsWeightless(target)))
            return;

        var ev = new MutationSymptomEvent(target);
        RaiseLocalEvent(ent, ref ev);
    }
}
