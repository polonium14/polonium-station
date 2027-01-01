using Content.Shared.FixedPoint;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// A lamp that makes washed off blood around it glow while it is switched on.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class UvLampComponent : Component
{
    /// <summary>
    /// How far the lamp reaches, in tiles.
    /// </summary>
    [DataField]
    public float Range = 3f;

    /// <summary>
    /// How often the lamp looks for blood.
    /// </summary>
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long the blood glows after the lamp last shone on it, in seconds.
    /// </summary>
    [DataField]
    public float GlowDuration = 2f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPulse;
}

/// <summary>
/// A pinpointer that, touched to fresh blood, points at whoever it came from.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class BloodTrakComponent : Component
{
    /// <summary>
    /// Blood older than this is no use.
    /// </summary>
    [DataField]
    public TimeSpan MaxBloodAge = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long a small stain is tracked.
    /// </summary>
    [DataField]
    public TimeSpan TrackTime = TimeSpan.FromMinutes(4);

    /// <summary>
    /// How long a big puddle is tracked.
    /// </summary>
    [DataField]
    public TimeSpan PuddleTrackTime = TimeSpan.FromMinutes(8);

    /// <summary>
    /// Volume from which a stain counts as a big puddle.
    /// </summary>
    [DataField]
    public FixedPoint2 PuddleVolume = 20;

    /// <summary>
    /// When the trail goes cold. Null when nothing is tracked.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? TrackUntil;
}
