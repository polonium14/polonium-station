using Content.Shared.Procedural;
using Content.Shared.Procedural.DungeonLayers;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Salvage.Magnet;

/// <summary>
/// A kind of asteroid the salvage magnet can offer, picked by weight for every asteroid offering.
/// </summary>
[Prototype]
public sealed partial class MagnetAsteroidVariantPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// Asteroid shapes this variant can appear on. Any shape if empty.
    /// </summary>
    [DataField]
    public List<ProtoId<DungeonConfigPrototype>> Configs = new();

    [DataField]
    public int OreLayerMultiplier = 1;

    /// <summary>
    /// Ore layers added on top of the rolled ones, each with its own chance to appear.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<OreDunGenPrototype>, float> ExtraOre = new();

    /// <summary>
    /// Marks the asteroid in the magnet window. Variants without it look like an ordinary asteroid.
    /// </summary>
    [DataField]
    public LocId? Label;
}
