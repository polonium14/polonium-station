using Content.Shared.Dataset;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Exodrone;

/// <summary>
/// What happens in an <see cref="ExodroneEncounterPrototype"/>. How often each kind shows up depends on the distance of the site.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class ExodroneEncounter;

/// <summary>
/// Cannot be skipped. Damages the drone unless it has the right tool.
/// </summary>
public sealed partial class ExodroneDangerEncounter : ExodroneEncounter
{
    [DataField(required: true)]
    public ProtoId<ExodroneToolPrototype> Tool;

    [DataField]
    public float Damage = 30f;

    /// <summary>
    /// If set, one entry is picked when the site is made and given to all texts as <c>$name</c>.
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype>? Names;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public LocId ToolDescription;

    [DataField(required: true)]
    public LocId NoToolDescription;

    [DataField(required: true)]
    public LocId ToolAction;

    [DataField(required: true)]
    public LocId NoToolAction;

    /// <summary>
    /// Logged when the tool prevents the damage.
    /// </summary>
    [DataField(required: true)]
    public LocId AvoidedLog;
}

/// <summary>
/// Gives loot after a while if the drone has the right tool.
/// </summary>
public sealed partial class ExodroneResourceEncounter : ExodroneEncounter
{
    [DataField(required: true)]
    public ProtoId<ExodroneToolPrototype> Tool;

    [DataField(required: true)]
    public EntityTableSelector Loot = default!;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How many times the loot can be taken.
    /// </summary>
    [DataField]
    public int Amount = 1;

    [DataField(required: true)]
    public LocId DiscoveryLog;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public LocId ToolDescription;

    [DataField(required: true)]
    public LocId NoToolDescription;

    [DataField(required: true)]
    public LocId Action;

    [DataField(required: true)]
    public LocId DelayText;

    [DataField(required: true)]
    public LocId SuccessLog;
}

/// <summary>
/// Exchanges something from the hold of the drone for something else.
/// </summary>
public sealed partial class ExodroneTraderEncounter : ExodroneEncounter
{
    /// <summary>
    /// What the trader takes. One is picked when the site is made.
    /// </summary>
    [DataField(required: true)]
    public List<ExodroneTradeGood> Wants = new();

    /// <summary>
    /// What the trader gives. One is picked when the site is made.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Gives = new();

    /// <summary>
    /// How many times the trader agrees to trade.
    /// </summary>
    [DataField]
    public int Amount = 1;

    /// <summary>
    /// Without this tool nobody knows what the trader wants. No tool is needed if not set.
    /// </summary>
    [DataField]
    public ProtoId<ExodroneToolPrototype>? Tool;
}

/// <summary>
/// Gives an ID card from the hold of the drone a new look.
/// </summary>
public sealed partial class ExodroneIdStyleEncounter : ExodroneEncounter
{
    [DataField(required: true)]
    public List<string> Styles = new();

    [DataField(required: true)]
    public LocId DiscoveryLog;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public LocId Action;

    [DataField(required: true)]
    public LocId SuccessLog;
}

[DataDefinition]
public sealed partial class ExodroneTradeGood
{
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Items made from this prototype or from any that inherits from it are accepted.
    /// </summary>
    [DataField]
    public string? Prototype;

    [DataField]
    public EntityWhitelist? Whitelist;
}

/// <summary>
/// Decides how much a scanner dish helps in scanning a site.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class ExoscanCheck;

/// <summary>
/// Dishes must be at least this far from each other.
/// </summary>
public sealed partial class ExoscanSpacingCheck : ExoscanCheck
{
    [DataField(required: true)]
    public float Distance;
}

/// <summary>
/// No other machine may work this close to the dish.
/// </summary>
public sealed partial class ExoscanQuietCheck : ExoscanCheck
{
    [DataField(required: true)]
    public float Range;
}

/// <summary>
/// The dish must not be a part of a station.
/// </summary>
public sealed partial class ExoscanOffStationCheck : ExoscanCheck;

/// <summary>
/// At least this many of the eight tiles around the dish must be walls.
/// </summary>
public sealed partial class ExoscanWallsCheck : ExoscanCheck
{
    [DataField(required: true)]
    public int Walls;
}

/// <summary>
/// Always met. Changes the power of every dish.
/// </summary>
public sealed partial class ExoscanPowerCheck : ExoscanCheck
{
    [DataField(required: true)]
    public float Multiplier;
}
