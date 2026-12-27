namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// An item that paints things in its own colour. Painting something twice cleans it.
/// </summary>
[RegisterComponent, Access(typeof(SlimePainterSystem))]
public sealed partial class SlimePainterComponent : Component
{
    [DataField(required: true)]
    public Color Color;
}
