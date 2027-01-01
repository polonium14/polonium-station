using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Genetics.Infusion;

/// <summary>
/// An organ changed by a DNA infuser, gives something to the body as long as it's inside.
/// </summary>
[RegisterComponent]
public sealed partial class InfusedOrganComponent : Component
{
    /// <summary>
    /// The set this organ counts towards.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<InfusionPrototype> Infusion;

    /// <summary>
    /// Status effects given to the body.
    /// </summary>
    [DataField]
    public List<EntProtoId<StatusEffectComponent>> Effects = new();

    /// <summary>
    /// Components given to the body. The ones that it already had are left alone.
    /// </summary>
    [DataField]
    public ComponentRegistry Components = new();

    /// <summary>
    /// Extra hunger every second.
    /// </summary>
    [DataField]
    public float Hunger;
}
