using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Salvage;

/// <summary>
/// Added to a station with a salvage magnet. Objects the magnet lets go drift away instead of vanishing,
/// and one of them can be moored to stay for the rest of the round.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SalvageMagnetDriftComponent : Component
{
    [DataField]
    public TimeSpan DriftTime = TimeSpan.FromSeconds(90);

    [DataField]
    public TimeSpan AccelerationTime = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Speed in meters per second a drifting object reaches after <see cref="AccelerationTime"/>.
    /// </summary>
    [DataField]
    public float DriftSpeed = 3.3f;

    /// <summary>
    /// How long before the magnet lets go the supply channel gets <see cref="HoldWarningMessage"/>.
    /// </summary>
    [DataField]
    public TimeSpan HoldWarning = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Radio message the magnet sends <see cref="HoldWarning"/> before it lets go.
    /// </summary>
    [DataField]
    public LocId HoldWarningMessage = "magnet-object-hold-warning-announcement";

    /// <summary>
    /// Whether <see cref="HoldWarningMessage"/> was already sent for the current hold.
    /// </summary>
    [DataField]
    public bool HoldWarned;

    [DataField, AutoNetworkedField]
    public EntityUid? MooredObject;
}
