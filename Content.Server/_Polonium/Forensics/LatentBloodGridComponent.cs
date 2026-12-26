namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Blood washed off the floors of a grid, invisible until something makes it glow.
/// </summary>
[RegisterComponent]
[Access(typeof(LatentBloodSystem))]
public sealed partial class LatentBloodGridComponent : Component
{
    public readonly Dictionary<Vector2i, LatentBloodStain> Stains = [];
}

public sealed class LatentBloodStain
{
    public readonly HashSet<string> Dnas = [];

    /// <summary>
    /// The glow showing this stain at the moment, if any.
    /// </summary>
    public EntityUid? Glow;
}
