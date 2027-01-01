using Robust.Shared.Containers;
using Robust.Shared.Map;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// The unique marks a gun's barrel and firing pin leave. Added on the first shot.
/// </summary>
[RegisterComponent]
[Access(typeof(BallisticsSystem))]
public sealed partial class BallisticGunComponent : Component
{
    public string Signature = string.Empty;
}

/// <summary>
/// A casing, bullet or bullet fragment carrying the marks of the gun it was fired from.
/// </summary>
[RegisterComponent]
[Access(typeof(BallisticsSystem))]
public sealed partial class BallisticTraceComponent : Component
{
    /// <summary>
    /// Marks of the gun, the same as in its <see cref="BallisticGunComponent"/>.
    /// </summary>
    public string Signature = string.Empty;

    /// <summary>
    /// Name of the round, which tells the caliber.
    /// </summary>
    public string Round = string.Empty;

    /// <summary>
    /// Whether this is a spent casing rather than a bullet.
    /// </summary>
    public bool Casing;

    /// <summary>
    /// Where the bullet was fired from.
    /// </summary>
    public MapCoordinates FiredFrom;
}

/// <summary>
/// Bullets stuck in someone's body.
/// </summary>
[RegisterComponent]
[Access(typeof(BallisticsSystem))]
public sealed partial class LodgedBulletsComponent : Component
{
    public const string ContainerId = "polonium_lodged_bullets";

    [ViewVariables]
    public Container Bullets = default!;
}
