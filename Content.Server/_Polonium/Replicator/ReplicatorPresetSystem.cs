using Content.Server._Impstation.Replicator;
using Content.Server._Polonium.Replicator.Components;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Components;

namespace Content.Server._Polonium.Replicator;

public sealed partial class ReplicatorPresetSystem : EntitySystem
{
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private ReplicatorModuleSystem _modules = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        // The stun ray has to be in hand before the modules boost it.
        SubscribeLocalEvent<ReplicatorPresetComponent, MapInitEvent>(OnMapInit, after: [typeof(ReplicatorSystem)]);
    }

    private void OnMapInit(Entity<ReplicatorPresetComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.JoinNest)
            JoinNearestNest(ent);

        if (!TryComp<ReplicatorModulesComponent>(ent, out var modules))
            return;

        if (ProtoMan.TryIndex(ent.Comp.Class, out var prototype))
            _modules.Specialize((ent, modules), prototype);

        foreach (var (moduleId, stages) in ent.Comp.Stages)
        {
            if (!ProtoMan.TryIndex(moduleId, out var module))
                continue;

            for (var i = 0; i < stages; i++)
            {
                _modules.Grow((ent, modules), module);
            }
        }
    }

    private void JoinNearestNest(EntityUid uid)
    {
        if (!TryComp<ReplicatorComponent>(uid, out var replicator) || replicator.MyNest != null)
            return;

        var position = _transform.GetMapCoordinates(uid);
        EntityUid? nearest = null;
        var nearestDistance = float.MaxValue;

        var query = EntityQueryEnumerator<ReplicatorNestComponent, TransformComponent>();
        while (query.MoveNext(out var nest, out _, out var xform))
        {
            if (xform.MapID != position.MapId)
                continue;

            var distance = (_transform.GetWorldPosition(xform) - position.Position).LengthSquared();
            if (distance >= nearestDistance)
                continue;

            nearest = nest;
            nearestDistance = distance;
        }

        if (nearest != null)
            _hive.JoinHive((uid, replicator), nearest.Value);
    }
}
