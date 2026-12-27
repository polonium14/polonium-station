using Content.Shared.Bed.Sleep;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class SpectralAscentMutationSystem : EntitySystem
{
    [Dependency] private EntityQuery<MutationComponent> _query = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<SpectralAscentMutationComponent, MutationComponent>();
        while (query.MoveNext(out var uid, out var comp, out var mutation))
        {
            if (comp.ActiveSpirit is not { } spirit)
                continue;

            if (now >= comp.EndTime
                || TerminatingOrDeleted(spirit)
                || mutation.Target is not { } body
                || !_transform.InRange(body, spirit, comp.Range))
            {
                Return((uid, comp));
            }
        }
    }

    [SubscribeLocalEvent]
    private void OnAction(Entity<SpectralAscentMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        var user = args.Performer;
        if (args.Handled || ent.Comp.ActiveSpirit != null || !_mind.TryGetMind(user, out var mindId, out var mind))
            return;

        args.Handled = true;
        var spirit = SpawnAtPosition(ent.Comp.Spirit, Transform(user).Coordinates);
        _transform.AttachToGridOrMap(spirit);
        ent.Comp.ActiveSpirit = spirit;
        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
        _popup.PopupEntity(Loc.GetString("mutation-spectral-ascent-leave"), spirit, user, PopupType.Medium);
        _mind.Visit(mindId, spirit, mind);
    }

    // getting hurt badly enough also breaks the connection, so nobody can hide from their own death
    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<SpectralAscentMutationComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            Return(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<SpectralAscentMutationComponent> ent, ref MutationRemovedEvent args)
    {
        Return(ent);
    }

    // the body was deleted together with its mutations
    [SubscribeLocalEvent]
    private void OnShutdown(Entity<SpectralAscentMutationComponent> ent, ref ComponentShutdown args)
    {
        Return(ent);
    }

    private void Return(Entity<SpectralAscentMutationComponent> ent)
    {
        if (ent.Comp.ActiveSpirit is not { } spirit)
            return;

        ent.Comp.ActiveSpirit = null;
        if (_query.CompOrNull(ent)?.Target is { } body && _mind.TryGetMind(body, out var mindId, out var mind) && mind.VisitingEntity == spirit)
            _mind.UnVisit(mindId, mind);

        if (!TerminatingOrDeleted(spirit))
            QueueDel(spirit);
    }
}
