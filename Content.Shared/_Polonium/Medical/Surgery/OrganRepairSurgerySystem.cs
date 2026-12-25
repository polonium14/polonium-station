using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery.Conditions;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared._Polonium.Body;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Medical.Surgery;

/// <summary>
/// Finds the organ a repair surgery works on. The repair itself is done on the server, see OrganRepairSystem.
/// </summary>
public sealed partial class OrganRepairSurgerySystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;

    /// <summary>
    /// The organ the surgery names, if the step can still repair it, with the integrity it would be brought to.
    /// </summary>
    public bool TryGetRepairable(EntityUid step, EntityUid body, EntityUid surgery, out Entity<OrganIntegrityComponent> organ, out FixedPoint2 target)
    {
        organ = default;
        target = FixedPoint2.Zero;
        return TryComp<SurgeryRepairOrganStepComponent>(step, out var repair)
            && TryComp<SurgeryOrganConditionComponent>(surgery, out var condition)
            && TryComp<BodyComponent>(body, out var bodyComp)
            && LimbTargetMap.TryGetOrganByCategory(EntityManager, bodyComp, condition.Category, out var uid)
            && TryGetRepairTarget(uid, repair.RepairTo, out organ, out target);
    }

    /// <summary>
    /// Whether the organ can still be repaired, once, to <paramref name="repairTo"/> of its full integrity,
    /// with the integrity it would be brought to.
    /// </summary>
    public bool TryGetRepairTarget(EntityUid uid, float repairTo, out Entity<OrganIntegrityComponent> organ, out FixedPoint2 target)
    {
        organ = default;
        target = FixedPoint2.Zero;
        if (HasComp<OrganRepairedComponent>(uid)
            || !TryComp<OrganIntegrityComponent>(uid, out var integrity)
            || integrity.IntegrityCap <= FixedPoint2.Zero
            || (integrity.OrganIntegrity / integrity.IntegrityCap).Float() >= repairTo && !FailureNeedsSurgery(uid))
            return false;

        organ = (uid, integrity);
        target = FixedPoint2.Max(integrity.IntegrityCap * repairTo, integrity.OrganIntegrity);
        return true;
    }

    /// <summary>
    /// Whether the organ is in a stage of failure that healing alone no longer ends.
    /// </summary>
    public bool FailureNeedsSurgery(EntityUid organ)
    {
        if (!TryComp<OrganFailureComponent>(organ, out var failure) || failure.Stage <= 0)
            return false;

        var stages = _proto.Index(failure.Failure).Stages;
        return stages[Math.Min(failure.Stage, stages.Count) - 1].NeedsSurgery;
    }

    /// <summary>
    /// The repair step is done when the organ needs no repair and its failure can still pass by healing,
    /// was repaired before or is dead.
    /// </summary>
    public bool IsStepComplete(EntityUid step, EntityUid body, EntityUid surgery)
    {
        return !HasComp<SurgeryRepairOrganStepComponent>(step) || !TryGetRepairable(step, body, surgery, out _, out _);
    }
}
