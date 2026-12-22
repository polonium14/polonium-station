using System.Numerics;
using Content.Server._Polonium.Photography;
using Content.Shared.Antag;
using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Server.Shuttles.Systems;
using Content.Shared.Body;
using Content.Shared.Cuffs;
using Content.Shared.Examine;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Objectives.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Objectives that ask for more than a dead target.
/// They sit next to <see cref="KillPersonConditionComponent"/> and refine the progress it sets.
/// </summary>
public sealed partial class KillObjectivesSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private EmergencyShuttleSystem _emergencyShuttle = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private HoldItemsConditionSystem _holdItems = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedCuffableSystem _cuffable = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedObjectivesSystem _objectives = default!;
    [Dependency] private TargetObjectiveSystem _target = default!;

    private static readonly ProtoId<OrganCategoryPrototype> HeadCategory = "Head";

    /// <summary>
    /// A photo shows 4x4 tiles around the clicked spot.
    /// </summary>
    private static readonly Vector2 PhotoSize = new(4f, 4f);

    private readonly HashSet<EntityUid> _held = new();
    private readonly HashSet<Entity<MobStateComponent>> _photographed = new();

    public override void Initialize()
    {
        base.Initialize();

        // one system has to use the same order for all of its subscriptions to an event
        Type[] afterKill = [typeof(KillPersonConditionSystem)];
        SubscribeLocalEvent<KillOnceConditionComponent, ObjectiveGetProgressEvent>(OnKillOnceProgress, after: afterKill);
        SubscribeLocalEvent<BeheadConditionComponent, ObjectiveGetProgressEvent>(OnBeheadProgress, after: afterKill);
        SubscribeLocalEvent<CallingCardConditionComponent, ObjectiveGetProgressEvent>(OnCallingCardProgress, after: afterKill);
        SubscribeLocalEvent<CorpsePhotoConditionComponent, ObjectiveGetProgressEvent>(OnCorpsePhotoProgress, after: afterKill);
        SubscribeLocalEvent<KillAndTakeConditionComponent, ObjectiveGetProgressEvent>(OnKillAndTakeProgress, after: afterKill);
        SubscribeLocalEvent<OtherObjectivesConditionComponent, ObjectiveGetProgressEvent>(OnOtherObjectivesProgress, after: afterKill);
        SubscribeLocalEvent<TargetEscapeConditionComponent, ObjectiveGetProgressEvent>(OnTargetEscapeProgress, after: afterKill);

        SubscribeLocalEvent<BeheadConditionComponent, ObjectiveAssignedEvent>(OnBeheadAssigned, after: [typeof(PickObjectiveTargetSystem)]);
        SubscribeLocalEvent<WarnTargetComponent, ObjectiveAfterAssignEvent>(OnWarnTarget);

        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<PhotographTakenEvent>(OnPhotographTaken);
    }

    private void OnKillOnceProgress(Entity<KillOnceConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (ent.Comp.Killed)
            args.Progress = 1f;
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || !_mind.TryGetMind(args.Target, out var mindId, out _))
            return;

        var query = EntityQueryEnumerator<KillOnceConditionComponent, TargetObjectiveComponent>();
        while (query.MoveNext(out var uid, out var comp, out var target))
        {
            if (_target.GetTarget(uid, out var targetMind, target) && targetMind == mindId)
                comp.Killed = true;
        }
    }

    private void OnBeheadAssigned(Entity<BeheadConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        if (args.Cancelled)
            return;

        if (_target.GetTarget(ent, out var target)
            && TryComp<MindComponent>(target, out var mind)
            && mind.OwnedEntity is { } body)
        {
            foreach (var organ in _body.EnumerateOrgans<OrganComponent>(body))
            {
                if (organ.Comp1.Category != HeadCategory)
                    continue;

                ent.Comp.Head = organ;
                ent.Comp.Body = body;
                return;
            }
        }

        // no head to cut off
        args.Cancelled = true;
    }

    private void OnBeheadProgress(Entity<BeheadConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = args.Mind.OwnedEntity is { } owner && IsCarryingHead(ent.Comp, owner)
            ? 1f
            : args.Progress * 0.5f;
    }

    private bool IsCarryingHead(BeheadConditionComponent comp, EntityUid owner)
    {
        if (comp.Head is not { } current || TerminatingOrDeleted(current))
            return false;

        while (_container.TryGetContainingContainer(current, out var container))
        {
            current = container.Owner;
            // still attached
            if (current == comp.Body)
                return false;

            if (current == owner)
                return true;
        }

        return false;
    }

    private void OnCallingCardProgress(Entity<CallingCardConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var hasCard = false;
        if (args.Progress > 0f
            && _target.GetTarget(ent, out var target)
            && TryComp<MindComponent>(target, out var mind)
            && (mind.OwnedEntity ?? GetEntity(mind.OriginalOwnedEntity)) is { } body)
        {
            // OwnedEntity is the ghost once the target leaves their body
            if (!HasComp<BodyComponent>(body) && GetEntity(mind.OriginalOwnedEntity) is { } original)
                body = original;

            hasCard = Carries<CallingCardComponent>(body);
        }

        args.Progress = Combine(args.Progress, hasCard);
    }

    private void OnCorpsePhotoProgress(Entity<CorpsePhotoConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var hasPhoto = false;
        if (args.Mind.OwnedEntity is { } owner && _target.GetTarget(ent, out var target))
        {
            _held.Clear();
            _holdItems.GetHeldEntities(owner, _held);
            foreach (var item in _held)
            {
                if (!TryComp<CorpsePhotoComponent>(item, out var photo) || !photo.Minds.Contains(target.Value))
                    continue;

                hasPhoto = true;
                break;
            }
        }

        args.Progress = Combine(args.Progress, hasPhoto);
    }

    private void OnPhotographTaken(ref PhotographTakenEvent args)
    {
        _photographed.Clear();
        _lookup.GetEntitiesIntersecting(args.Coordinates.MapId, Box2.CenteredAround(args.Coordinates.Position, PhotoSize), _photographed);
        foreach (var mob in _photographed)
        {
            if (!_mobState.IsDead(mob, mob)
                || !TryComp<MindContainerComponent>(mob, out var mindContainer)
                || GetLastMind((mob, mindContainer)) is not { } mind
                || !_examine.InRangeUnOccluded(args.User, mob, ExamineSystemShared.MaxRaycastRange))
                continue;

            EnsureComp<CorpsePhotoComponent>(args.Photograph).Minds.Add(mind);
        }
    }

    /// <summary>
    /// Mind of a body, also when its player already left it as a ghost.
    /// </summary>
    private EntityUid? GetLastMind(Entity<MindContainerComponent> body)
    {
        if (body.Comp.Mind is { } current)
            return current;

        var netBody = GetNetEntity(body);
        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var uid, out var mind))
        {
            if (mind.OriginalOwnedEntity == netBody)
                return uid;
        }

        return null;
    }

    private void OnKillAndTakeProgress(Entity<KillAndTakeConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var hasItem = false;
        if (args.Mind.OwnedEntity is { } owner)
        {
            _held.Clear();
            _holdItems.GetHeldEntities(owner, _held);
            foreach (var item in _held)
            {
                if (!TryComp<StealTargetComponent>(item, out var steal) || !steal.StealGroup.Contains(ent.Comp.StealGroup))
                    continue;

                hasItem = true;
                break;
            }
        }

        args.Progress = Combine(args.Progress, hasItem);
    }

    private void OnWarnTarget(Entity<WarnTargetComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (!_target.GetTarget(ent, out var target)
            || !TryComp<MindComponent>(target, out var mind)
            || _mind.TryFindObjective((target.Value, mind), ent.Comp.Objective, out _)
            || !_mind.TryAddObjective(target.Value, mind, ent.Comp.Objective))
            return;

        if (mind.OwnedEntity is { } body)
            _antag.SendBriefing(body, Loc.GetString(ent.Comp.Message), Color.Crimson, null);
    }

    private void OnOtherObjectivesProgress(Entity<OtherObjectivesConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var total = 0f;
        var count = 0;
        foreach (var objective in args.Mind.Objectives)
        {
            // helping another traitor depends on their progress, which could depend on this one
            if (objective == ent.Owner
                || HasComp<OtherObjectivesConditionComponent>(objective)
                || HasComp<HelpProgressConditionComponent>(objective))
                continue;

            total += _objectives.GetProgress(objective, (args.MindId, args.Mind)) ?? 0f;
            count++;
        }

        args.Progress = count == 0 ? 1f : total / count;
    }

    private void OnTargetEscapeProgress(Entity<TargetEscapeConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 0f;
        if (!_target.GetTarget(ent, out var target)
            || !TryComp<MindComponent>(target, out var mind)
            || mind.OwnedEntity is not { } body
            || _mind.IsCharacterDeadIc(mind)
            || !_emergencyShuttle.IsTargetEscaping(body))
            return;

        args.Progress = _cuffable.IsCuffed(body) ? 0.5f : 1f;
    }

    private bool Carries<T>(EntityUid holder) where T : IComponent
    {
        _held.Clear();
        _holdItems.GetHeldEntities(holder, _held);
        foreach (var item in _held)
        {
            if (HasComp<T>(item))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Half for the kill, half for the extra part.
    /// </summary>
    private static float Combine(float? killProgress, bool extra)
    {
        return (killProgress ?? 0f) * 0.5f + (extra ? 0.5f : 0f);
    }
}
