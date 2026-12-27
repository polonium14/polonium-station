using Content.Shared.Eye.Blinding.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class XRayMutationSystem : EntitySystem
{
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<XRayMutationComponent, MutationComponent>();
        while (query.MoveNext(out _, out var comp, out var mutation))
        {
            if (comp.EndTime is { } end && now >= end)
                Stop(comp, mutation.Target);
        }
    }

    [SubscribeLocalEvent]
    private void OnAction(Entity<XRayMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled || !TryComp<EyeComponent>(args.Performer, out var eye) || !eye.DrawFov)
            return;

        args.Handled = true;
        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
        _eye.SetDrawFov(args.Performer, false, eye);

        if (!_random.Prob(ent.Comp.EyeDamageChance))
            return;

        _popup.PopupEntity(Loc.GetString("mutation-x-ray-hurt"), args.Performer, args.Performer, PopupType.MediumCaution);
        _blindable.AdjustEyeDamage(args.Performer, 1);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<XRayMutationComponent> ent, ref MutationRemovedEvent args)
    {
        Stop(ent.Comp, args.Target);
    }

    private void Stop(XRayMutationComponent comp, EntityUid? target)
    {
        if (comp.EndTime == null)
            return;

        comp.EndTime = null;
        if (target is { } mob && TryComp<EyeComponent>(mob, out var eye))
            _eye.SetDrawFov(mob, true, eye);
    }
}
