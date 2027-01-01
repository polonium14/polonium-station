using Content.Shared.Research.Prototypes;
using Content.Shared.Tag;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Research;

/// <summary>
/// A task for scientists: scan a number of different kinds of something to make a technology cheaper.
/// </summary>
[Prototype]
public sealed partial class ResearchExperimentPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// What to do. Gets the number of objects as "amount".
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// The experiment makes technologies of this discipline cheaper.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<TechDisciplinePrototype> Discipline;

    /// <summary>
    /// Objects that count.
    /// </summary>
    [DataField(required: true)]
    public EntityWhitelist Whitelist = default!;

    /// <summary>
    /// Objects that do not count, even if they fit the whitelist. Prototypes that inherit from these still count.
    /// </summary>
    [DataField]
    public HashSet<EntProtoId> Excluded = new();

    /// <summary>
    /// Objects with the same one of these tags are one kind, even if their prototypes differ.
    /// </summary>
    [DataField]
    public List<ProtoId<TagPrototype>> KindTags = new();

    /// <summary>
    /// How many objects of different kinds have to be scanned.
    /// </summary>
    [DataField]
    public int Amount = 1;
}
