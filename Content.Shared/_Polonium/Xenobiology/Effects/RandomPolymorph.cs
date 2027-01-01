using Content.Shared.EntityEffects;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Turns the target into one of the given forms.
/// </summary>
public sealed partial class RandomPolymorph : EntityEffectBase<RandomPolymorph>
{
    [DataField(required: true)]
    public List<ProtoId<PolymorphPrototype>> Prototypes = new();
}
