using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crossbreed that turns monkey cubes into baby slimes.
/// </summary>
[RegisterComponent, Access(typeof(SlimeReproductiveSystem))]
public sealed partial class SlimeReproductiveComponent : Component
{
    [DataField(required: true)]
    public ProtoId<SlimeBreedPrototype> Breed;

    [DataField]
    public ProtoId<TagPrototype> CubeTag = "MonkeyCube";

    /// <summary>
    /// How many cubes make one slime.
    /// </summary>
    [DataField]
    public int Cost = 3;

    /// <summary>
    /// The cubes absorbed so far.
    /// </summary>
    [DataField]
    public int Cubes;
}
