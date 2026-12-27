using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;
using Content.Shared.NPC.Systems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class BefriendSystem : EntityEffectSystem<MobStateComponent, Befriend>
{
    [Dependency] private NpcFactionSystem _faction = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<Befriend> args)
    {
        if (args.User is not { } user)
            return;

        _faction.IgnoreEntity(entity.Owner, user);
        if (TryComp<XenoSlimeComponent>(entity, out var slime))
            slime.Friends.Add(user);
    }
}
