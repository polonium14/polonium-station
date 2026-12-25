using Robust.Client.Graphics;

namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// A dotted line along the bottom edge of the box, like the line under a filled field on a paper form.
/// </summary>
public sealed class StyleBoxDotted : StyleBox
{
    public Color DotColor;

    /// <summary>Dot size in virtual pixels.</summary>
    public float DotSize = 1;

    /// <summary>Gap between dots in virtual pixels.</summary>
    public float Gap = 2;

    public StyleBoxDotted()
    {
    }

    public StyleBoxDotted(StyleBoxDotted other) : base(other)
    {
        DotColor = other.DotColor;
        DotSize = other.DotSize;
        Gap = other.Gap;
    }

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        var size = MathF.Max(1, MathF.Round(DotSize * uiScale));
        var step = size + MathF.Max(1, MathF.Round(Gap * uiScale));
        var top = box.Bottom - size;

        for (var x = box.Left; x + size <= box.Right; x += step)
        {
            handle.DrawRect(new UIBox2(x, top, x + size, box.Bottom), DotColor);
        }
    }
}
