using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// The body a player currently has in a Gun Deathmatch match. Every life gets a new one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause, UnsavedComponent]
[Access(typeof(SharedGunDeathmatchSystem))]
public sealed partial class GunDeathmatchFighterComponent : Component
{
    /// <summary>
    /// Null when everyone fights everyone.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ProtoId<GunDeathmatchTeamPrototype>? Team;

    [DataField, AutoNetworkedField]
    public int Level = 1;

    /// <summary>
    /// Points gathered towards the next level, by the whole team if there is one.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Points;

    /// <summary>
    /// Points the player has brought to the team during the match.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Earned;

    /// <summary>
    /// Alone in the lead, worth more points when killed.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Leader;

    /// <summary>
    /// 1 to 3 for those with the most kills, 0 for everyone else.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Place;

    /// <summary>
    /// Until then nothing hurts the body, unless it attacks first.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan ProtectedUntil;
}
