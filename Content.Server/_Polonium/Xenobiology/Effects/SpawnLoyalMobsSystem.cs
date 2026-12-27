using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.EntityTable;
using Content.Shared.NPC.Systems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class SpawnLoyalMobsSystem : EntityEffectSystem<TransformComponent, SpawnLoyalMobs>
{
    [Dependency] private EntityTableSystem _table = default!;
    [Dependency] private NpcFactionSystem _faction = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<SpawnLoyalMobs> args)
    {
        foreach (var id in _table.GetSpawns(args.Effect.Table))
        {
            var mob = SpawnNextToOrDrop(id, entity);
            if (args.User is { } user)
                _faction.IgnoreEntity(mob, user);
        }
    }
}
