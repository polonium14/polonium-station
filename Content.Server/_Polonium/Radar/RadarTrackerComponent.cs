namespace Content.Server._Polonium.Radar;

/// <summary>
/// Shows this entity on mass scanners while its item toggle is on.
/// </summary>
[RegisterComponent, Access(typeof(RadarTrackerSystem))]
public sealed partial class RadarTrackerComponent : Component
{
    /// <summary>
    /// How far from the scanner the tracker can still be picked up, in meters.
    /// </summary>
    [DataField]
    public float Range = 120f;
}
