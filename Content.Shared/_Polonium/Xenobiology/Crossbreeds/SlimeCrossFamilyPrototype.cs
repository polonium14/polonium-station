using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A kind of crossbreed. It exists in the colour of every breed in <see cref="Crosses"/>.
/// </summary>
[Prototype]
public sealed partial class SlimeCrossFamilyPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// How to use a crossbreed of this kind. Shown in the guidebook and when looking at one.
    /// </summary>
    [DataField(required: true)]
    public LocId Usage;

    /// <summary>
    /// The breed that two of the three slimes in a compressor have to be.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<SlimeBreedPrototype> Breed;

    /// <summary>
    /// What comes out of the compressor for each breed of the third slime.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<SlimeBreedPrototype>, EntProtoId> Crosses = new();
}
