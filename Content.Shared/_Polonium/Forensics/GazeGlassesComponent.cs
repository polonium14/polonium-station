namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Glasses that tell the wearer what people around them are looking at.
/// </summary>
[RegisterComponent]
public sealed partial class GazeGlassesComponent : Component
{
    [DataField]
    public float Range = 4f;

    /// <summary>
    /// How often one person can be reported, so that nobody floods the wearer's chat.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When each person can be reported again. Used by the server only.
    /// </summary>
    public readonly Dictionary<EntityUid, TimeSpan> NextReport = [];
}
