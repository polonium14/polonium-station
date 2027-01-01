using Content.Server._Polonium.Genetics.Mutations;
using Content.Shared.Hands.EntitySystems;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class DropItemSymptomSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<DropItemSymptomComponent> ent, ref MutationSymptomEvent args)
    {
        _hands.TryDrop(args.Target);
    }
}
