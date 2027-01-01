using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;
using Content.Shared.Whitelist;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class NearbyEffectsSystem : EntityEffectSystem<TransformComponent, NearbyEffects>
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<NearbyEffects> args)
    {
        // The effects can spawn and delete things, so the search has to be over before the first one.
        var origin = _transform.GetMapCoordinates(entity, entity.Comp);
        var targets = _lookup.GetEntitiesInRange(origin, args.Effect.Radius, LookupFlags.Uncontained);
        foreach (var target in targets)
        {
            if (target == entity.Owner
                || args.Effect.SparesUser && target == args.User
                || TerminatingOrDeleted(target)
                || _whitelist.IsWhitelistFail(args.Effect.Whitelist, target)
                || _whitelist.IsWhitelistPass(args.Effect.Blacklist, target)
                || !_examine.InRangeUnOccluded(entity, target, args.Effect.Radius))
            {
                continue;
            }

            _effects.ApplyEffects(target, args.Effect.Effects, args.Scale, args.User);
        }
    }
}
