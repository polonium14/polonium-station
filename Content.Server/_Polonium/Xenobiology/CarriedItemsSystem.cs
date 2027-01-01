using Content.Shared.Item;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Looks through everything that a creature has on it.
/// </summary>
public sealed partial class CarriedItemsSystem : EntitySystem
{
    /// <summary>
    /// How deep to look: a cell in a tool in a bag is on the third level.
    /// </summary>
    private const int MaxDepth = 4;

    [Dependency] private SharedContainerSystem _container = default!;

    /// <summary>
    /// Collects the items held, worn and stored by a creature, along with what is inside them.
    /// </summary>
    public List<EntityUid> GetCarried(EntityUid uid)
    {
        var items = new List<EntityUid>();
        Collect(uid, items, 0);
        return items;
    }

    private void Collect(EntityUid uid, List<EntityUid> items, int depth)
    {
        if (depth >= MaxDepth || !TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in _container.GetAllContainers(uid, manager))
        {
            foreach (var item in container.ContainedEntities)
            {
                // Organs, actions and status effects are kept in containers as well.
                if (!HasComp<ItemComponent>(item))
                    continue;

                items.Add(item);
                Collect(item, items, depth + 1);
            }
        }
    }

    /// <summary>
    /// Finds the creature that an item is on, however many bags it is in.
    /// </summary>
    public EntityUid? GetCarrier(EntityUid item)
    {
        var uid = item;
        while (_container.TryGetContainingContainer(uid, out var container))
        {
            uid = container.Owner;
        }

        return uid == item ? null : uid;
    }
}
