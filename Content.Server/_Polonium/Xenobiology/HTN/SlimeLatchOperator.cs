using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.HTN.PrimitiveTasks;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.DoAfter;

namespace Content.Server._Polonium.Xenobiology.HTN;

/// <summary>
/// Makes a slime wrap itself around the creature next to it.
/// </summary>
public sealed partial class SlimeLatchOperator : HTNOperator
{
    [Dependency] private IEntityManager _entity = default!;

    private XenoSlimeLatchSystem _latch = default!;

    [DataField(required: true)]
    public string TargetKey = string.Empty;

    public override void Initialize(IDependencyCollection deps)
    {
        base.Initialize(deps);
        _latch = _entity.System<XenoSlimeLatchSystem>();
    }

    public override HTNOperatorStatus Update(NPCBlackboard blackboard, float frameTime)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);
        if (!_entity.TryGetComponent<XenoSlimeComponent>(owner, out var slime)
            || !blackboard.TryGetValue<EntityUid>(TargetKey, out var target, _entity))
        {
            return HTNOperatorStatus.Failed;
        }

        if (slime.Victim != null)
            return HTNOperatorStatus.Finished;

        if (_entity.HasComponent<ActiveDoAfterComponent>(owner))
            return HTNOperatorStatus.Continuing;

        return _latch.TryStartLatch((owner, slime), target)
            ? HTNOperatorStatus.Continuing
            : HTNOperatorStatus.Failed;
    }
}
