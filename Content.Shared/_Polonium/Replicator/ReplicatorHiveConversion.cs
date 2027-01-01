using Content.Shared.Maps;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator;

/// <summary>
/// What a station wall becomes when the hive takes it over.
/// </summary>
[DataDefinition, Virtual]
public partial class ReplicatorWallConversion
{
    [DataField(required: true)]
    public EntProtoId Wall;

    [DataField(required: true)]
    public EntProtoId ReinforcedWall;

    /// <summary>
    /// Walls whose destruction threshold is at least this much damage become <see cref="ReinforcedWall"/>.
    /// </summary>
    [DataField]
    public float ReinforcedThreshold = 300;
}

/// <summary>
/// How whole tiles, with the walls on them, are turned over to the hive.
/// </summary>
[DataDefinition]
public sealed partial class ReplicatorHiveConversion : ReplicatorWallConversion
{
    [DataField(required: true)]
    public ProtoId<ContentTileDefinition> Tile;

    [DataField]
    public EntProtoId? ConvertEffect;

    [DataField]
    public float ConvertEffectChance = 1f;

    [DataField]
    public SoundSpecifier? ConvertSound;

    [DataField]
    public TimeSpan ConvertSoundInterval = TimeSpan.FromSeconds(0.15);

    [ViewVariables]
    public TimeSpan NextConvertSound;
}
