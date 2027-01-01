using Content.Shared.Examine;
using Content.Shared.Mobs.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.StatusEffectNew;
using Robust.Server.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class DarknessCloakMutationSystem : EntitySystem
{
    // no light reaches further than this
    private const float MaxLightRadius = 12f;

    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityQuery<MapLightComponent> _mapLightQuery = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private readonly HashSet<Entity<PointLightComponent>> _lights = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<DarknessCloakMutationComponent, MutationComponent>();
        while (query.MoveNext(out _, out var comp, out var mutation))
        {
            if (now < comp.NextCheck || mutation.Target is not { } mob)
                continue;

            comp.NextCheck = now + comp.Interval;
            if (_mob.IsAlive(mob) && IsDark(mob, comp.MaxLight))
                _status.TrySetStatusEffectDuration(mob, comp.Effect);
            else
                _status.TryRemoveStatusEffect(mob, comp.Effect);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<DarknessCloakMutationComponent> ent, ref MutationRemovedEvent args)
    {
        _status.TryRemoveStatusEffect(args.Target, ent.Comp.Effect);
    }

    private bool IsDark(EntityUid mob, float maxLight)
    {
        var position = _transform.GetMapCoordinates(mob);
        // planets are lit everywhere
        if (_transform.GetMap(mob) is { } map && _mapLightQuery.TryComp(map, out var ambient))
        {
            var color = ambient.AmbientLightColor;
            if (MathF.Max(color.R, MathF.Max(color.G, color.B)) > maxLight)
                return false;
        }

        _lights.Clear();
        _lookup.GetEntitiesInRange(position, MaxLightRadius, _lights, LookupFlags.Uncontained | LookupFlags.Approximate);
        var total = 0f;
        foreach (var (uid, light) in _lights)
        {
            if (!light.Enabled || light.Energy <= 0f)
                continue;

            var distance = (_transform.GetWorldPosition(uid) - position.Position).Length();
            if (distance >= light.Radius || !_examine.InRangeUnOccluded(uid, position, light.Radius))
                continue;

            total += light.Energy * (1f - distance / light.Radius);
            if (total > maxLight)
                return false;
        }

        return true;
    }
}
