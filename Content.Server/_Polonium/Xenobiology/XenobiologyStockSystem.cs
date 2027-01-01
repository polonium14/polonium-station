using Content.Shared.Storage;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Loading xenobiology machines by hand or straight out of a bag, and emptying them.
/// </summary>
public sealed partial class XenobiologyStockSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;

    private readonly List<EntityUid> _found = new();

    /// <summary>
    /// Moves an item, or the matching contents of a bag, into a machine for as long as there is room.
    /// </summary>
    /// <param name="used">What the machine was used with.</param>
    /// <param name="container">Where the items go.</param>
    /// <param name="max">The most items the container can hold.</param>
    /// <param name="accepts">Whether the machine takes the item.</param>
    /// <param name="stored">How many items were moved.</param>
    /// <returns>False if there was nothing for the machine in there.</returns>
    public bool TryLoad(EntityUid used, BaseContainer container, int max, Predicate<EntityUid> accepts, out int stored)
    {
        stored = 0;
        _found.Clear();
        if (accepts(used))
        {
            _found.Add(used);
        }
        else if (TryComp<StorageComponent>(used, out var storage))
        {
            foreach (var item in storage.Container.ContainedEntities)
            {
                if (accepts(item))
                    _found.Add(item);
            }
        }

        foreach (var item in _found)
        {
            if (container.Count < max && _container.Insert(item, container))
                stored++;
        }

        return _found.Count > 0;
    }

    /// <summary>
    /// Leaves the contents of a machine that is being deleted on the floor.
    /// </summary>
    public void DropContents(BaseContainer container)
    {
        // Nothing has to be saved when the whole grid or map goes away.
        var xform = Transform(container.Owner);
        if (!TerminatingOrDeleted(xform.ParentUid))
            _container.EmptyContainer(container, true, xform.Coordinates);
    }
}
