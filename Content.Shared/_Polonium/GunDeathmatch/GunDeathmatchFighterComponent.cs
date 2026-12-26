using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// The body a player currently has in a Gun Deathmatch match. Every life gets a new one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause, UnsavedComponent]
[Access(typeof(SharedGunDeathmatchSystem))]
public sealed partial class GunDeathmatchFighterComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Level = 1;

    /// <summary>
    /// Points gathered towards the next level.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Points;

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
