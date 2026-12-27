using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// The part of a Gun Deathmatch match every player sees on the screen. Sits on the game rule.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(SharedGunDeathmatchSystem))]
public sealed partial class GunDeathmatchMatchComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<GunDeathmatchLadderPrototype> Ladder;

    /// <summary>
    /// The weapon drawn for every level, from the first one.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<EntProtoId> Weapons = [];

    /// <summary>
    /// When the match is decided by the highest level.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// The highest level anyone has reached.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int TopLevel;

    /// <summary>
    /// Name of the player who is alone on the highest level. Null if there is more than one.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string? LeaderName;

    /// <summary>
    /// How the teams are doing. Empty when everyone fights everyone.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public List<GunDeathmatchTeamStatus> Teams = [];
}

/// <param name="Cost">Points the team needs to leave the level.</param>
/// <param name="Weapons">The weapon drawn for every level, from the first one.</param>
[Serializable, NetSerializable]
public readonly record struct GunDeathmatchTeamStatus(
    ProtoId<GunDeathmatchTeamPrototype> Team,
    int Level,
    int Points,
    int Cost,
    List<EntProtoId> Weapons);
