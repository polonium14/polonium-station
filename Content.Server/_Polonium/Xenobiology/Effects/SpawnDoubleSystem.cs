using Content.Server.Cloning;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Robust.Shared.Spawners;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class SpawnDoubleSystem : EntityEffectSystem<HumanoidProfileComponent, SpawnDouble>
{
    [Dependency] private CloningSystem _cloning = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<HumanoidProfileComponent> entity, ref EntityEffectEvent<SpawnDouble> args)
    {
        var coords = _transform.GetMapCoordinates(entity);
        if (!_cloning.TryCloning(entity, coords, args.Effect.Settings, out var clone))
            return;

        if (args.Effect.Lifetime is { } lifetime)
            EnsureComp<TimedDespawnComponent>(clone.Value).Lifetime = (float) lifetime.TotalSeconds;

        if (args.Effect.TransferMind && _mind.TryGetMind(entity, out var mindId, out var mind))
            _mind.TransferTo(mindId, clone.Value, mind: mind);

        _effects.ApplyEffects(clone.Value, args.Effect.Effects, 1f, args.User);
    }
}
