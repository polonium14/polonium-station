using Content.Shared.FixedPoint;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// What a limb was hurt with, and when. Read by the autopsy.
/// </summary>
[RegisterComponent]
[Access(typeof(WoundLogSystem))]
public sealed partial class WoundLogComponent : Component
{
    /// <summary>
    /// The oldest entry first.
    /// </summary>
    public List<WoundLogEntry> Entries = [];
}

/// <summary>
/// One hit.
/// </summary>
/// <param name="Time">Round time of the hit.</param>
/// <param name="Kind">What the wound looks like.</param>
/// <param name="Source">What made it, null when it cannot be told.</param>
/// <param name="Damage">How much damage the limb took.</param>
public readonly record struct WoundLogEntry(TimeSpan Time, LocId Kind, string? Source, FixedPoint2 Damage);

/// <summary>
/// When a body died, and whether that death was examined already.
/// </summary>
[RegisterComponent]
[Access(typeof(WoundLogSystem))]
public sealed partial class DeathRecordComponent : Component
{
    public TimeSpan DiedAt;

    public bool Autopsied;
}
