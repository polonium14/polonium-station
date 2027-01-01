using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// The ring of assimilation that spreads over the station from a released beacon.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ReplicatorAssimilationWaveComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan StartTime;

    /// <summary>
    /// Tiles per second.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Speed = 9f;

    [DataField, AutoNetworkedField]
    public float MaxRadius;

    [IncludeDataField]
    public ReplicatorHiveConversion Conversion = new();

    /// <summary>
    /// What every humanoid the wave reaches is rebuilt into.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Replicator;

    /// <summary>
    /// What every other creature the wave reaches is turned into.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Remains;

    [DataField]
    public SoundSpecifier? Sound;

    [ViewVariables]
    public EntityUid Grid;

    [ViewVariables]
    public EntityUid? Nest;

    [ViewVariables]
    public List<(float Distance, Vector2i Indices)> Tiles = new();

    [ViewVariables]
    public int NextTile;
}
