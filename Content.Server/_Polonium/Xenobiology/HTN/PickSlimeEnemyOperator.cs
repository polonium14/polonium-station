using System.Threading;
using System.Threading.Tasks;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Server.NPC.Pathfinding;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Mobs.Systems;

namespace Content.Server._Polonium.Xenobiology.HTN;

/// <summary>
/// Sends a slime after whoever hurt it, or whom it was ordered to attack.
/// </summary>
public sealed partial class PickSlimeEnemyOperator : HTNOperator
{
    [Dependency] private IEntityManager _entity = default!;

    private MobStateSystem _mobState = default!;
    private PathfindingSystem _pathfinding = default!;

    [DataField(required: true)]
    public string TargetKey = string.Empty;

    [DataField(required: true)]
    public string TargetCoordinatesKey = string.Empty;

    [DataField]
    public string PathfindKey = NPCBlackboard.PathfindKey;

    public override void Initialize(IDependencyCollection deps)
    {
        base.Initialize(deps);
        _mobState = _entity.System<MobStateSystem>();
        _pathfinding = _entity.System<PathfindingSystem>();
    }

    public override async Task<(bool Valid, Dictionary<string, object>? Effects)> Plan(
        NPCBlackboard blackboard,
        CancellationToken cancelToken)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        if (!_entity.TryGetComponent<XenoSlimeComponent>(owner, out var slime)
            || slime.Enemy is not { } enemy
            || _entity.Deleted(enemy)
            || _mobState.IsDead(enemy))
        {
            return (false, null);
        }

        var path = await _pathfinding.GetPath(owner, enemy, slime.RetaliateRange, cancelToken);
        if (path.Result != PathResult.Path || !_entity.TryGetComponent(enemy, out TransformComponent? xform))
            return (false, null);

        return (true, new Dictionary<string, object>
        {
            { TargetKey, enemy },
            { TargetCoordinatesKey, xform.Coordinates },
            { PathfindKey, path },
        });
    }
}
