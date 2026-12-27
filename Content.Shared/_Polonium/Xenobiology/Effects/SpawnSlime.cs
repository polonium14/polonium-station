using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Makes a slime that treats whoever caused the effect as a friend.
/// </summary>
public sealed partial class SpawnSlime : EntityEffectBase<SpawnSlime>
{
    [DataField]
    public ProtoId<SlimeBreedPrototype> Breed = "Grey";
}
