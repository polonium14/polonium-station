using Content.Shared._Polonium.Infiltrator;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Works out where the locators of the infiltrators point.
/// </summary>
public sealed partial class InfiltratorLocatorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InfiltratorObjectiveSystem _objectives = default!;
    [Dependency] private InfiltratorRuleSystem _rule = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const float HereRange = 2f;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);
    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;
        var query = EntityQueryEnumerator<InfiltratorLocatorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var locator, out var xform))
        {
            UpdateLocator((uid, locator), xform);
        }
    }

    /// <summary>
    /// Points the locator at an objective of the team or at the cruiser.
    /// </summary>
    public void SetTarget(Entity<InfiltratorLocatorComponent?> ent, int target)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        ent.Comp.Target = target;
        UpdateLocator((ent, ent.Comp), Transform(ent));
    }

    private void UpdateLocator(Entity<InfiltratorLocatorComponent> ent, TransformComponent xform)
    {
        var state = InfiltratorLocatorState.Lost;
        byte direction = 0;

        if (TryGetTarget(ent, out var target, out var grid) && _transform.GetMapId(target) == xform.MapID)
        {
            var offset = _transform.ToMapCoordinates(target).Position - _transform.GetWorldPosition(xform);
            if (grid != null && xform.GridUid == grid || offset.LengthSquared() <= HereRange * HereRange)
            {
                state = InfiltratorLocatorState.Here;
            }
            else
            {
                state = InfiltratorLocatorState.Direction;
                var angle = offset.ToWorldAngle().Reduced().FlipPositive();
                direction = (byte) ((int) Math.Round(angle.Theta / Math.Tau * InfiltratorLocatorComponent.Directions) % InfiltratorLocatorComponent.Directions);
            }
        }

        if (ent.Comp.State == state && ent.Comp.Direction == direction)
            return;

        ent.Comp.State = state;
        ent.Comp.Direction = direction;
        Dirty(ent);
    }

    /// <param name="grid">Set if the target is a whole grid and being aboard is enough to have found it.</param>
    private bool TryGetTarget(Entity<InfiltratorLocatorComponent> ent, out EntityCoordinates target, out EntityUid? grid)
    {
        target = default;
        grid = null;
        if (!_rule.TryGetRule(ent, out var rule))
            return false;

        if (ent.Comp.Target != InfiltratorLocatorComponent.ShuttleTarget)
        {
            return ent.Comp.Target < rule.Comp.Objectives.Count
                && Exists(rule.Comp.Objectives[ent.Comp.Target])
                && _objectives.TryGetLocation(rule.Comp.Objectives[ent.Comp.Target], ent, out target);
        }

        if (rule.Comp.Shuttle is not { } shuttle || TerminatingOrDeleted(shuttle))
            return false;

        grid = shuttle;
        target = Transform(shuttle).Coordinates;
        return true;
    }
}
