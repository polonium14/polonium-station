using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// A paper form torn off a printer roll: a flat sheet with a row of half holes along its top edge.
/// </summary>
public sealed class StyleBoxPaper : StyleBox
{
    private const int HoleSegments = 8;

    // Reused between draws, because the sandbox forbids stackalloc. UI is drawn on one thread.
    private static readonly Vector2[] Vertices = new Vector2[HoleSegments + 2];

    public Color PaperColor;

    /// <summary>Color seen through the holes, the background the paper lies on.</summary>
    public Color HoleColor;

    /// <summary>Hole radius in virtual pixels.</summary>
    public float HoleRadius = 5;

    /// <summary>Distance between hole centers in virtual pixels.</summary>
    public float HoleSpacing = 14;

    public StyleBoxPaper()
    {
    }

    public StyleBoxPaper(StyleBoxPaper other) : base(other)
    {
        PaperColor = other.PaperColor;
        HoleColor = other.HoleColor;
        HoleRadius = other.HoleRadius;
        HoleSpacing = other.HoleSpacing;
    }

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        handle.DrawRect(box, PaperColor);

        var radius = HoleRadius * uiScale;
        var spacing = HoleSpacing * uiScale;
        if (radius <= 0 || spacing <= radius * 2 || box.Width < spacing)
            return;

        // Center the row so both ends of the sheet look the same.
        var count = (int) (box.Width / spacing);
        var start = box.Center.X - (count - 1) * spacing / 2;

        var vertices = Vertices;
        var holeColor = StyleBoxRounded.PrimitiveColor(HoleColor);
        for (var h = 0; h < count; h++)
        {
            var center = new Vector2(start + h * spacing, box.Top);
            vertices[0] = center;
            for (var s = 0; s <= HoleSegments; s++)
            {
                var angle = MathF.PI * s / HoleSegments;
                vertices[s + 1] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }

            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, vertices, holeColor);
        }
    }
}
