using System.Threading;
using System.Threading.Tasks;
using Content.Server._Polonium.Xenobiology.Crossbreeds;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server.NPC.Pathfinding;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Humanoid;
using Content.Shared.NPC.Systems;

namespace Content.Server._Polonium.Xenobiology.HTN;

/// <summary>
/// Finds the closest creature that a slime wants to eat. Animals go first, people only when the slime is hungry.
/// </summary>
public sealed partial class PickSlimeFoodOperator : HTNOperator
{
    /// <summary>
    /// How many creatures to look for a path to before giving up for now.
    /// </summary>
    private const int MaxPaths = 3;

    [Dependency] private IEntityManager _entity = default!;

    private NpcFactionSystem _faction = default!;
    private PathfindingSystem _pathfinding = default!;
    private SharedTransformSystem _transform = default!;
    private XenoSlimeLatchSystem _latch = default!;
    private XenoSlimeSystem _slime = default!;
    private XenoSlimeTraitSystem _trait = default!;

    [DataField]
    public string RangeKey = "IdleRange";

    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField(required: true)]
    public string TargetCoordinatesKey = string.Empty;

    [DataField]
    public string PathfindKey = NPCBlackboard.PathfindKey;

    public override void Initialize(IDependencyCollection deps)
    {
        base.Initialize(deps);
        _faction = _entity.System<NpcFactionSystem>();
        _pathfinding = _entity.System<PathfindingSystem>();
        _transform = _entity.System<SharedTransformSystem>();
        _latch = _entity.System<XenoSlimeLatchSystem>();
        _slime = _entity.System<XenoSlimeSystem>();
        _trait = _entity.System<XenoSlimeTraitSystem>();
    }

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(
        NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        if (!_entity.TryGetComponent<XenoSlimeComponent>(owner, out var slime)
            || slime.Docile
            || slime.Victim != null
            || !blackboard.TryGetValue<float>(RangeKey, out var range, _entity))
        {
            return (false, null);
        }

        var huntsPeople = _slime.GetHunger(owner) < slime.HuntPeopleHunger
            && _trait.GetTrait(owner) is not { SparesPeople: true };
        var origin = _transform.GetWorldPosition(owner);
        var targets = new List<(EntityUid Uid, bool Person, float Distance)>();
        foreach (var uid in _faction.GetNearbyHostiles(owner, range))
        {
            if (!_latch.IsEdible(uid) || _slime.IsFriend((owner, slime), uid))
                continue;

            var person = _entity.HasComponent<HumanoidProfileComponent>(uid);
            if (!person || huntsPeople)
                targets.Add((uid, person, (_transform.GetWorldPosition(uid) - origin).LengthSquared()));
        }

        targets.Sort(static (a, b) => a.Person == b.Person
            ? a.Distance.CompareTo(b.Distance)
            : a.Person.CompareTo(b.Person));

        for (var i = 0; i < targets.Count && i < MaxPaths; i++)
        {
            var target = targets[i].Uid;
            var path = await _pathfinding.GetPath(owner, target, range, cancelToken);
            if (path.Result != PathResult.Path || !_entity.TryGetComponent(target, out TransformComponent? xform))
                continue;

            return (true, new Dictionary<string, object>
            {
                { TargetKey, target },
                { TargetCoordinatesKey, xform.Coordinates },
                { PathfindKey, path },
            });
        }

        return (false, null);
    }
}
