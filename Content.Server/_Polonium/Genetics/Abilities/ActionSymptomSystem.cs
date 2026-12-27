using Content.Server._Polonium.Genetics.Mutations;
using Content.Shared.Actions.Components;
using Content.Shared.Actions;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class ActionSymptomSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<ActionSymptomComponent> ent, ref MutationSymptomEvent args)
    {
        if (!TryComp<ActionMutationComponent>(ent, out var mutation) ||
            _actions.GetAction(mutation.ActionEntity) is not { } action ||
            _actions.IsCooldownActive(action.Comp) ||
            !HasComp<InstantActionComponent>(action))
            return;

        _actions.PerformAction(args.Target, action);
    }
}
