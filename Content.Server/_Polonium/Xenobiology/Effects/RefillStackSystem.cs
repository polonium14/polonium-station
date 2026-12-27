using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class RefillStackSystem : EntityEffectSystem<TransformComponent, RefillStack>
{
    [Dependency] private CarriedItemsSystem _carried = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedStackSystem _stack = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<RefillStack> args)
    {
        if (TryRefill(entity, args.Effect.Materials, args.Effect.Amount))
            return;

        var items = _carried.GetCarried(entity);
        _random.Shuffle(items);
        foreach (var item in items)
        {
            if (TryRefill(item, args.Effect.Materials, args.Effect.Amount))
                return;
        }
    }

    /// <summary>
    /// Adds to a stack of one of the materials, as long as there is room for more.
    /// </summary>
    public bool TryRefill(EntityUid uid, HashSet<ProtoId<StackPrototype>> materials, int amount)
    {
        if (!TryComp<StackComponent>(uid, out var stack)
            || !materials.Contains(stack.StackTypeId)
            || _stack.GetAvailableSpace(stack) is var space && space <= 0)
        {
            return false;
        }

        _stack.SetCount((uid, stack), stack.Count + Math.Min(amount, space));
        return true;
    }
}
