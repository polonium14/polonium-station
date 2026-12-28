using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// What a fight leaves behind: a body, a casing, a puddle. It fades out and disappears after a while.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause, UnsavedComponent]
[Access(typeof(SharedGunDeathmatchSystem))]
public sealed partial class GunDeathmatchLitterComponent : Component
{
    /// <summary>
    /// How long the fading takes.
    /// </summary>
    public static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(1.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan RemoveAt;
}
