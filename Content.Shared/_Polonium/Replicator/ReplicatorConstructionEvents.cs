using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Maps;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Replicator;

public sealed partial class ReplicatorConvertFloorActionEvent : InstantActionEvent
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(0.5);

    [DataField]
    public int Cost = 10;

    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Tile;

    [DataField]
    public EntProtoId? Effect;
}

public sealed partial class ReplicatorConvertWallActionEvent : WorldTargetActionEvent
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(0.75);

    [DataField]
    public int Cost = 20;

    [DataField(required: true)]
    public ReplicatorWallConversion Conversion = new();

    [DataField]
    public EntProtoId? Effect;
}

public sealed partial class ReplicatorReinforceWallActionEvent : WorldTargetActionEvent
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(8);

    [DataField]
    public int Cost = 300;

    /// <summary>
    /// Only walls of this prototype can be reinforced.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Wall;

    [DataField(required: true)]
    public EntProtoId ReinforcedWall;

    [DataField]
    public EntProtoId? Effect;
}

public sealed partial class ReplicatorBuildActionEvent : WorldTargetActionEvent
{
    [DataField(required: true)]
    public EntProtoId Prototype;

    [DataField]
    public int Cost;

    [DataField]
    public TimeSpan Delay;

    [DataField]
    public EntProtoId? Effect;
}

public sealed partial class ReplicatorHolowallActionEvent : InstantActionEvent
{
    [DataField(required: true)]
    public EntProtoId Prototype;

    [DataField]
    public int Cost;
}

/// <summary>
/// Raised before a replicator places a structure. The structure is not built when a fail reason is set.
/// </summary>
[ByRefEvent]
public record struct ReplicatorBuildAttemptEvent(EntityUid User, EntProtoId Prototype, EntityCoordinates Location)
{
    public string? FailReason;
}

[Serializable, NetSerializable]
public sealed partial class ReplicatorConvertFloorDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetCoordinates Location;

    [DataField]
    public ProtoId<ContentTileDefinition> Tile;

    [DataField]
    public int Cost;

    [DataField]
    public EntProtoId? Effect;

    private ReplicatorConvertFloorDoAfterEvent()
    {
    }

    public ReplicatorConvertFloorDoAfterEvent(NetCoordinates location, ProtoId<ContentTileDefinition> tile, int cost, EntProtoId? effect)
    {
        Location = location;
        Tile = tile;
        Cost = cost;
        Effect = effect;
    }

    public override DoAfterEvent Clone() => this;
}

/// <summary>
/// The wall is the target of the do-after.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class ReplicatorReplaceWallDoAfterEvent : DoAfterEvent
{
    [DataField]
    public EntProtoId Replacement;

    [DataField]
    public int Cost;

    [DataField]
    public EntProtoId? Effect;

    private ReplicatorReplaceWallDoAfterEvent()
    {
    }

    public ReplicatorReplaceWallDoAfterEvent(EntProtoId replacement, int cost, EntProtoId? effect)
    {
        Replacement = replacement;
        Cost = cost;
        Effect = effect;
    }

    public override DoAfterEvent Clone() => this;
}

[Serializable, NetSerializable]
public sealed partial class ReplicatorBuildDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetCoordinates Location;

    [DataField]
    public EntProtoId Prototype;

    [DataField]
    public int Cost;

    [DataField]
    public NetEntity? Effect;

    /// <summary>
    /// Set when the build is paid with the sheets in hand instead of the nest's stock.
    /// </summary>
    [DataField]
    public ProtoId<ReplicatorStructurePrototype>? Structure;

    private ReplicatorBuildDoAfterEvent()
    {
    }

    public ReplicatorBuildDoAfterEvent(NetCoordinates location, EntProtoId prototype, int cost, NetEntity? effect,
        ProtoId<ReplicatorStructurePrototype>? structure = null)
    {
        Location = location;
        Prototype = prototype;
        Cost = cost;
        Effect = effect;
        Structure = structure;
    }

    public override DoAfterEvent Clone() => this;
}
