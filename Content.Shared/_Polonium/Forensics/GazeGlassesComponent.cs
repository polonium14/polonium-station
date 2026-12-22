namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Glasses that tell the wearer what people around them are looking at.
/// </summary>
[RegisterComponent]
public sealed partial class GazeGlassesComponent : Component
{
    [DataField]
    public float Range = 4f;
}
