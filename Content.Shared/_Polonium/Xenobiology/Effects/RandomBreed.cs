using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Turns a slime into another breed.
/// </summary>
public sealed partial class RandomBreed : EntityEffectBase<RandomBreed>
{
    [DataField(required: true)]
    public List<ProtoId<SlimeBreedPrototype>> Breeds = new();
}
