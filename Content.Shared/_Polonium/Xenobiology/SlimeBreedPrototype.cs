using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// A colour of slime: what it looks like, what its core does and what it can mutate into.
/// </summary>
[Prototype]
public sealed partial class SlimeBreedPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public Color Color;

    /// <summary>
    /// The extract a slime grinder takes out of this slime.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Extract;

    /// <summary>
    /// How far from the grey slime the breed is. Only used to lay out the guidebook tree.
    /// </summary>
    [DataField]
    public int Tier;

    /// <summary>
    /// The most slimes an adult can split into.
    /// </summary>
    [DataField]
    public int MaxOffspring = 4;

    /// <summary>
    /// The chance for each offspring to be one of <see cref="Mutations"/>.
    /// </summary>
    [DataField]
    public float MutationChance = 0.45f;

    [DataField]
    public List<ProtoId<SlimeBreedPrototype>> Mutations = new();

    [DataField]
    public SlimeSpecialMutation? Special;

    /// <summary>
    /// Used instead of the usual sprite and colour of a baby and of an adult.
    /// </summary>
    [DataField]
    public ResPath? BabySprite;

    /// <inheritdoc cref="BabySprite"/>
    [DataField]
    public ResPath? AdultSprite;

    /// <summary>
    /// The ID of a shader drawn over the slime. Shader prototypes only exist on the client.
    /// </summary>
    [DataField]
    public string? Shader;
}
