using Content.Shared.Body;
using Robust.Shared.Prototypes;

namespace Content.Shared._Shitmed.Body;

public sealed partial class BodyRejuvenateSystem
{
    /// <summary>
    /// Grows back a single missing organ or limb that the body had when it was created.
    /// It fails if the body part that it should be attached to is also missing.
    /// </summary>
    /// <returns>The new organ, null if nothing was missing.</returns>
    public EntityUid? TryRespawnOrgan(Entity<BodyComponent> ent, ProtoId<OrganCategoryPrototype> category)
    {
        if (ent.Comp.Organs is not { } organs || !TryComp<InitialBodyComponent>(ent, out var initial))
            return null;

        EntProtoId? proto = null;
        foreach (var (id, organ) in initial.Organs)
        {
            if (id == category)
                proto = organ;
        }

        if (proto == null)
            return null;

        var present = new Dictionary<ProtoId<OrganCategoryPrototype>, EntityUid>();
        foreach (var organ in organs.ContainedEntities)
        {
            if (TryComp<OrganComponent>(organ, out var comp) && comp.Category is { } organCategory)
                present[organCategory] = organ;
        }

        if (present.ContainsKey(category))
            return null;

        EntityUid? parent = null;
        foreach (var (parentCategory, children) in initial.Relationships ?? [])
        {
            if (!children.Contains(category))
                continue;

            if (!present.TryGetValue(parentCategory, out var found))
                return null;

            parent = found;
            break;
        }

        var spawned = Spawn(proto, Transform(ent).Coordinates);
        if (!_container.Insert(spawned, organs))
        {
            Del(spawned);
            return null;
        }

        if (parent is { } attached)
            _organRelation.Relate(attached, spawned);

        return spawned;
    }
}
