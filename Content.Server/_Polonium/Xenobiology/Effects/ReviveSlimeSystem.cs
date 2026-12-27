using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class ReviveSlimeSystem : EntityEffectSystem<XenoSlimeComponent, ReviveSlime>
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    protected override void Effect(Entity<XenoSlimeComponent> entity, ref EntityEffectEvent<ReviveSlime> args)
    {
        if (!_mobState.IsDead(entity))
            return;

        _damageable.ClearAllDamage(entity.Owner);
        _mobState.ChangeMobState(entity, MobState.Alive);
    }
}
