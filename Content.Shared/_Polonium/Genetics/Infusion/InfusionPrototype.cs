using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Genetics.Infusion;

/// <summary>
/// What a DNA infuser does to somebody with the DNA of an animal.
/// </summary>
[Prototype]
public sealed partial class InfusionPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Creatures that this DNA can be taken from. Everything that inherits from them works too.
    /// </summary>
    [DataField]
    public HashSet<EntProtoId> Sources = new();

    /// <summary>
    /// The infuser needs at least this tier to understand the DNA.
    /// </summary>
    [DataField]
    public int Tier = 1;

    /// <summary>
    /// Organs that the infuser can put into the body, a random one at a time.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId<InfusedOrganComponent>> Organs = new();

    /// <summary>
    /// How many of the organs are needed for the bonus, 0 if there is no bonus.
    /// </summary>
    [DataField]
    public int BonusOrgans;

    /// <summary>
    /// Message for the infused person when they get the bonus.
    /// </summary>
    [DataField]
    public LocId? BonusMessage;

    /// <summary>
    /// Status effects of the bonus.
    /// </summary>
    [DataField]
    public List<EntProtoId<StatusEffectComponent>> Effects = new();

    /// <summary>
    /// Components of the bonus.
    /// </summary>
    [DataField]
    public ComponentRegistry Components = new();
}
