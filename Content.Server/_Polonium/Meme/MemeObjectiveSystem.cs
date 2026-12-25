using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Server.Shuttles.Systems;
using Content.Shared._Polonium.Meme;
using Content.Shared._Polonium.Objectives;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Body.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeObjectiveSystem : EntitySystem
{
    [Dependency] private EmergencyShuttleSystem _shuttle = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MemeSystem _meme = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private TargetObjectiveSystem _target = default!;

    private static readonly TimeSpan TargetCheckInterval = TimeSpan.FromSeconds(10);
    private TimeSpan _nextTargetCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MemeObjectiveComponent, GetStealCarriersEvent>(OnGetStealCarriers);
        SubscribeLocalEvent<MemeEvacuateConditionComponent, ObjectiveAssignedEvent>(OnEvacuateAssigned);
        SubscribeLocalEvent<MemeEvacuateConditionComponent, ObjectiveAfterAssignEvent>(OnEvacuateAfterAssign);
        SubscribeLocalEvent<MemeEvacuateConditionComponent, ObjectiveGetProgressEvent>(OnEvacuateProgress);
        SubscribeLocalEvent<MemeInfectConditionComponent, ObjectiveGetProgressEvent>(OnInfectProgress);
    }

    private Entity<MemeComponent>? GetMeme(EntityUid mind)
    {
        var query = EntityQueryEnumerator<MemeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_meme.HasPlayed((uid, comp), mind) && !EntityManager.IsQueuedForDeletion(uid))
                return (uid, comp);
        }

        return null;
    }

    private List<EntityUid> GetCarriers(EntityUid mind)
    {
        var carriers = new List<EntityUid>();
        if (GetMeme(mind) is not { } meme)
            return carriers;

        var query = EntityQueryEnumerator<MemeTraceComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (!HasComp<BrainComponent>(uid) && (uid == meme.Comp.Host || _meme.GetDepth(meme, uid) != MemeDepth.None))
                carriers.Add(uid);
        }

        return carriers;
    }

    private void OnGetStealCarriers(Entity<MemeObjectiveComponent> ent, ref GetStealCarriersEvent args)
    {
        args.Carriers = GetCarriers(args.MindId);
    }

    private void OnEvacuateAssigned(Entity<MemeEvacuateConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        ent.Comp.Target = _meme.ByPlayers(ent.Comp.PeopleByPlayers);
    }

    private void OnEvacuateAfterAssign(Entity<MemeEvacuateConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Title, ("count", ent.Comp.Target)), args.Meta);
    }

    private void OnEvacuateProgress(Entity<MemeEvacuateConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var rescued = 0;
        foreach (var uid in GetCarriers(args.MindId))
        {
            if (!_mobState.IsDead(uid) && _shuttle.IsTargetEscaping(uid))
                rescued++;
        }

        args.Progress = ent.Comp.Target > 0 ? MathF.Min(1f, (float) rescued / ent.Comp.Target) : 1f;
    }

    private void OnInfectProgress(Entity<MemeInfectConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = _target.GetTarget(ent, out var target)
                        && CompOrNull<MindComponent>(target)?.OwnedEntity is { } body
                        && !_mobState.IsDead(body)
                        && GetCarriers(args.MindId).Contains(body)
            ? 1f
            : 0f;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextTargetCheck)
            return;

        _nextTargetCheck = _timing.CurTime + TargetCheckInterval;
        var query = EntityQueryEnumerator<MemeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (TryComp<MindComponent>(comp.Mind, out var mind))
                ReplaceLostTarget((uid, comp), (comp.Mind.Value, mind));
        }
    }

    private void ReplaceLostTarget(Entity<MemeComponent> meme, Entity<MindComponent> mind)
    {
        var index = mind.Comp.Objectives.FindIndex(HasComp<MemeInfectConditionComponent>);
        if (index < 0
            || !_target.GetTarget(mind.Comp.Objectives[index], out var target)
            || !HasLeft(target.Value)
            || Prototype(mind.Comp.Objectives[index])?.ID is not { } proto)
            return;

        _mind.TryRemoveObjective(mind, mind, index);
        _meme.InformTarget(meme, _mind.TryAddObjective(mind, mind, proto));
    }

    private bool HasLeft(EntityUid mind)
    {
        if (!TryComp<MindComponent>(mind, out var comp))
            return true;

        // The body of a ghost may still be lying around.
        var body = HasComp<GhostComponent>(comp.OwnedEntity) || comp.OwnedEntity == null
            ? GetEntity(comp.OriginalOwnedEntity)
            : comp.OwnedEntity;

        return TerminatingOrDeleted(body) || HasComp<CryostorageContainedComponent>(body) && Paused(body.Value);
    }
}
