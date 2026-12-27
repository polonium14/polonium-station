using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Zombies;

namespace Content.Server._Polonium.Genetics.Mutations;

/// <summary>
/// The zombie virus rewrites the DNA, so mutations don't stack with the powers of a zombie.
/// </summary>
public sealed partial class ZombieMutationSystem : EntitySystem
{
    [Dependency] private MutationSystem _mutation = default!;

    [SubscribeLocalEvent]
    private void OnZombified(Entity<MutatableComponent> ent, ref EntityZombifiedEvent args)
    {
        _mutation.ClearMutations(ent.AsNullable(), null);
    }
}
