using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class SpawnAtMutationSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnAction(Entity<SpawnAtMutationComponent> ent, ref MutationWorldActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        SpawnAtPosition(ent.Comp.Proto, args.Target);
    }
}
