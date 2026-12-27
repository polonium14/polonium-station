// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Actions;

namespace Content.Server._Polonium.Genetics.Mutations;

public sealed partial class ActionMutationSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ActionMutationComponent, MutationAddedEvent>(OnAdded);
        SubscribeLocalEvent<ActionMutationComponent, MutationRemovedEvent>(OnRemoved);
    }

    private void OnAdded(Entity<ActionMutationComponent> ent, ref MutationAddedEvent args)
    {
        _actions.AddAction(args.Target.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action, container: ent.Owner);
    }

    private void OnRemoved(Entity<ActionMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (ent.Comp.ActionEntity is {} action)
            _actions.RemoveProvidedAction(args.Target.Owner, ent.Owner, action);
    }
}
