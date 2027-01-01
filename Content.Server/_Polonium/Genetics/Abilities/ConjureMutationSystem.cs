// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Hands.EntitySystems;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class ConjureMutationSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<ConjureMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var item = SpawnNextToOrDrop(ent.Comp.Item, args.Performer);
        _hands.PickupOrDrop(args.Performer, item);
    }
}
