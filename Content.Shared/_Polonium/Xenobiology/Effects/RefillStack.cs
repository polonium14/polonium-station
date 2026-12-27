using Content.Shared.EntityEffects;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Adds to a stack of material, or to a random one among the things a creature carries.
/// </summary>
public sealed partial class RefillStack : EntityEffectBase<RefillStack>
{
    [DataField]
    public int Amount = 1;

    /// <summary>
    /// The materials that can grow. Everything else stays as it is.
    /// </summary>
    [DataField(required: true)]
    public HashSet<ProtoId<StackPrototype>> Materials = new();
}
