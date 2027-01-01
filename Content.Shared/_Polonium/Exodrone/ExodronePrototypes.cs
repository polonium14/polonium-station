using Content.Shared.Dataset;
using Content.Shared.EntityTable;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Exodrone;

/// <summary>
/// What a site is like. Decides which encounters and adventures can be found there.
/// </summary>
[Serializable, NetSerializable]
public enum ExodroneSiteTrait : byte
{
    Ruins,
    Technology,
    Station,
    Alien,
    Habitable,
    Space,
    Surface,
    Ship,
    Civilized,
}

/// <summary>
/// Bands reported by a point scan. They hint at what waits on the site.
/// </summary>
[Serializable, NetSerializable]
public enum ExodroneBand : byte
{
    Plasma,
    Life,
    Technology,
    Radiation,
    Density,
}

/// <summary>
/// A tool that takes one slot of an exploration drone.
/// Its ID is also a quality in adventures, equal to 1 when the drone carries the tool.
/// </summary>
[Prototype]
public sealed partial class ExodroneToolPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;
}

/// <summary>
/// A kind of place that a wide scan can find.
/// </summary>
[Prototype]
public sealed partial class ExodroneSitePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// May use the <c>$name</c> argument, picked from <see cref="Names"/>.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <inheritdoc cref="Name"/>
    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public ProtoId<LocalizedDatasetPrototype>? Names;

    [DataField]
    public HashSet<ExodroneSiteTrait> Traits = new();

    /// <summary>
    /// Band readings of the site itself. Those of its encounters are added on top.
    /// </summary>
    [DataField]
    public Dictionary<ExodroneBand, int> Bands = new();

    /// <summary>
    /// Messages for exploration that finds nothing.
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype> Fluff = "ExodroneFluffGeneric";

    [DataField]
    public float Weight = 1f;
}

/// <summary>
/// Something with a single screen that a drone can run into on a site.
/// </summary>
[Prototype]
public sealed partial class ExodroneEncounterPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Shown in the description of a site after a deep scan.
    /// </summary>
    [DataField]
    public LocId? DeepScan;

    /// <summary>
    /// The site must have all of these.
    /// </summary>
    [DataField]
    public HashSet<ExodroneSiteTrait> RequiredTraits = new();

    /// <summary>
    /// The site must have none of these.
    /// </summary>
    [DataField]
    public HashSet<ExodroneSiteTrait> ExcludedTraits = new();

    [DataField]
    public Dictionary<ExodroneBand, int> Bands = new();

    /// <summary>
    /// Weight among the encounters of the same category.
    /// </summary>
    [DataField]
    public float Weight = 1f;

    [DataField(required: true)]
    public ExodroneEncounter Encounter = default!;
}

/// <summary>
/// Requires the scanner dishes to be set up in some way before they can scan a site.
/// </summary>
[Prototype]
public sealed partial class ExoscanConditionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public ExoscanCheck Check = default!;
}

/// <summary>
/// A text adventure found on a site. Each can be found once per round.
/// </summary>
[Prototype]
public sealed partial class ExodroneAdventurePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <inheritdoc cref="ExodroneEncounterPrototype.RequiredTraits"/>
    [DataField]
    public HashSet<ExodroneSiteTrait> RequiredTraits = new();

    [DataField]
    public Dictionary<ExodroneBand, int> Bands = new();

    /// <summary>
    /// One of these tables is rolled for a won adventure.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<EntityTablePrototype>> Loot = new();

    /// <summary>
    /// Starting values of qualities. Any other quality starts at 0.
    /// </summary>
    [DataField]
    public Dictionary<string, int> Qualities = new();

    /// <summary>
    /// Checked in order after every change of qualities.
    /// </summary>
    [DataField]
    public List<ExodroneAdventureTrigger> Triggers = new();

    [DataField(required: true)]
    public string Start = default!;

    [DataField(required: true)]
    public Dictionary<string, ExodroneAdventureNode> Nodes = new();
}

/// <summary>
/// Sends the drone to a node as soon as the requirements are met.
/// </summary>
[DataDefinition]
public sealed partial class ExodroneAdventureTrigger
{
    [DataField(required: true)]
    public string Node = default!;

    [DataField(required: true)]
    public List<ExodroneAdventureRequirement> Requirements = new();
}

[DataDefinition]
public sealed partial class ExodroneAdventureNode
{
    /// <summary>
    /// May use the <c>$site</c> argument and the qualities of the adventure.
    /// </summary>
    [DataField(required: true)]
    public LocId Text;

    [DataField(required: true)]
    public SpriteSpecifier Image = default!;

    /// <summary>
    /// Applied when the drone enters the node.
    /// </summary>
    [DataField]
    public List<ExodroneAdventureEffect> Effects = new();

    [DataField(required: true)]
    public List<ExodroneAdventureChoice> Choices = new();
}

[DataDefinition]
public sealed partial class ExodroneAdventureChoice
{
    [DataField(required: true)]
    public LocId Text;

    /// <summary>
    /// The node this leads to. Not set if the choice ends the adventure.
    /// </summary>
    [DataField]
    public string? Node;

    /// <summary>
    /// How the adventure ends if <see cref="Node"/> is not set.
    /// </summary>
    [DataField]
    public ExodroneAdventureResult Result;

    [DataField]
    public TimeSpan Delay;

    [DataField]
    public LocId? DelayText;

    /// <summary>
    /// The choice is hidden until all of these are met.
    /// </summary>
    [DataField]
    public List<ExodroneAdventureRequirement> Requirements = new();

    [DataField]
    public List<ExodroneAdventureEffect> Effects = new();
}

/// <summary>
/// A quality must be between <see cref="Min"/> and <see cref="Max"/>, inclusive.
/// </summary>
[DataDefinition]
public sealed partial class ExodroneAdventureRequirement
{
    [DataField(required: true)]
    public string Quality = default!;

    [DataField]
    public int Min = int.MinValue;

    [DataField]
    public int Max = int.MaxValue;

    /// <summary>
    /// The quality must be outside of the range instead.
    /// </summary>
    [DataField]
    public bool Invert;
}

/// <summary>
/// Sets a quality to, or changes it by, a random value between <see cref="Min"/> and <see cref="Max"/>, inclusive.
/// </summary>
[DataDefinition]
public sealed partial class ExodroneAdventureEffect
{
    [DataField(required: true)]
    public string Quality = default!;

    [DataField]
    public bool Set;

    [DataField(required: true)]
    public int Min;

    [DataField(required: true)]
    public int Max;
}

public enum ExodroneAdventureResult : byte
{
    /// <summary>
    /// No loot, and the drone loses a part of its integrity.
    /// </summary>
    Failure,

    /// <summary>
    /// The drone is lost.
    /// </summary>
    Death,

    /// <summary>
    /// The drone gets loot.
    /// </summary>
    Success,
}
