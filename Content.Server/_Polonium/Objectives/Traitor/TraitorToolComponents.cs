using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Objectives;
using Content.Shared.Preferences;
using Content.Shared.Random;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Copies data out of a machine and turns into another item, usually a steal target.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class DataExtractorComponent : Component
{
    /// <summary>
    /// Machines that have the data.
    /// </summary>
    [DataField(required: true)]
    public EntityWhitelist Whitelist = new();

    [DataField(required: true)]
    public EntProtoId Result;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(20);
}

/// <summary>
/// One use tool that hacks a communications console to call in a threat. The station AI gets alerted.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class CommsInterceptorComponent : Component
{
    [DataField(required: true)]
    public ProtoId<WeightedRandomPrototype> Threats;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(30);
}

/// <summary>
/// Requires calling in a threat with the <see cref="CommsInterceptorComponent"/> given for this objective.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class CommsHackConditionComponent : Component
{
    [ViewVariables]
    public bool Completed;
}

/// <summary>
/// Adds the made up person of a <see cref="ForgedRecordConditionComponent"/> to the station records.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class RecordForgerComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(10);
}

/// <summary>
/// Requires a person that doesn't exist to be in the station records.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class ForgedRecordConditionComponent : Component
{
    /// <summary>
    /// Jobs the person can have.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<JobPrototype>> Jobs = new();

    /// <summary>
    /// Gets "name" and "job".
    /// </summary>
    [DataField(required: true)]
    public LocId Title;

    [ViewVariables]
    public HumanoidCharacterProfile? Profile;

    [ViewVariables]
    public ProtoId<JobPrototype> Job;

    /// <summary>
    /// The record made with <see cref="RecordForgerComponent"/>.
    /// </summary>
    [ViewVariables]
    public StationRecordKey? Record;
}

/// <summary>
/// Requires spreading contact poison on a few valuable items. Gives one poison paper for each.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class PoisonItemsConditionComponent : Component
{
    [DataField(required: true)]
    public List<PoisonTarget> Candidates = new();

    [DataField]
    public int MinItems = 2;

    [DataField]
    public int MaxItems = 3;

    [DataField(required: true)]
    public EntProtoId Paper;

    /// <summary>
    /// Gets "items".
    /// </summary>
    [DataField(required: true)]
    public LocId Title;

    [ViewVariables]
    public List<ProtoId<StealTargetGroupPrototype>> Targets = new();

    [ViewVariables]
    public HashSet<ProtoId<StealTargetGroupPrototype>> Poisoned = new();
}

/// <summary>
/// An item that can be picked for <see cref="PoisonItemsConditionComponent"/>.
/// </summary>
[DataDefinition]
public sealed partial class PoisonTarget
{
    [DataField(required: true)]
    public ProtoId<StealTargetGroupPrototype> Group;

    /// <summary>
    /// The agent can't have this job, as it is their own item.
    /// </summary>
    [DataField]
    public ProtoId<JobPrototype>? Owner;
}

/// <summary>
/// Spreads its reagents on an item. Works once.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class PoisonPaperComponent : Component
{
    [DataField(required: true)]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Material of the fibers it leaves on the item.
    /// </summary>
    [DataField]
    public LocId FiberMaterial = "traitor-objective-poison-paper-fibers";

    [DataField]
    public bool Used;
}

/// <summary>
/// The first person to pick this item up without gloves gets poisoned. Can be washed off with soap.
/// </summary>
[RegisterComponent, Access(typeof(TraitorToolsSystem))]
public sealed partial class ContactPoisonComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();
}
