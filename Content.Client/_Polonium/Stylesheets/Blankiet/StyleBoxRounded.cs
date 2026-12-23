using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// A flat box with rounded corners and an optional border, drawn without textures so it stays sharp at any UI scale.
/// </summary>
public sealed class StyleBoxRounded : StyleBox
{
    private const int CornerSegments = 4;

    // Reused between draws, because the sandbox forbids stackalloc. UI is drawn on one thread.
    private static readonly Vector2[] Vertices = new Vector2[2 + 4 * (CornerSegments + 1)];

    public Color BackgroundColor;
    public Color BorderColor;

    /// <summary>Border width in virtual pixels, or 0 for no border.</summary>
    public float BorderThickness;

    /// <summary>Corner radius in virtual pixels.</summary>
    public float Radius = 4;

    public StyleBoxRounded()
    {
    }

    public StyleBoxRounded(StyleBoxRounded other) : base(other)
    {
        BackgroundColor = other.BackgroundColor;
        BorderColor = other.BorderColor;
        BorderThickness = other.BorderThickness;
        Radius = other.Radius;
    }

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        var radius = Radius * uiScale;
        var thickness = BorderThickness * uiScale;
        if (thickness > 0)
        {
            DrawRounded(handle, box, radius, BorderColor);

            // Too small to have anything inside the border, such as while a control is laid out for the first time.
            if (box.Width <= thickness * 2 || box.Height <= thickness * 2)
                return;

            box = new UIBox2(box.Left + thickness, box.Top + thickness, box.Right - thickness, box.Bottom - thickness);
            radius = MathF.Max(0, radius - thickness);
        }

        DrawRounded(handle, box, radius, BackgroundColor);
    }

    /// <summary>
    /// Fills <paramref name="box"/> with rounded corners as one triangle fan around its center.
    /// </summary>
    public static void DrawRounded(DrawingHandleScreen handle, UIBox2 box, float radius, Color color)
    {
        if (box.Width <= 0 || box.Height <= 0)
            return;

        radius = MathF.Min(radius, MathF.Min(box.Width, box.Height) / 2);
        if (radius <= 0)
        {
            handle.DrawRect(box, color);
            return;
        }

        var vertices = Vertices;
        var i = 0;
        vertices[i++] = box.Center;

        // Corners clockwise from the top left, in screen space where Y grows down.
        AddCorner(vertices, ref i, new Vector2(box.Left + radius, box.Top + radius), radius, MathF.PI);
        AddCorner(vertices, ref i, new Vector2(box.Right - radius, box.Top + radius), radius, MathF.PI * 1.5f);
        AddCorner(vertices, ref i, new Vector2(box.Right - radius, box.Bottom - radius), radius, 0);
        AddCorner(vertices, ref i, new Vector2(box.Left + radius, box.Bottom - radius), radius, MathF.PI * 0.5f);
        vertices[i] = vertices[1];

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, vertices, PrimitiveColor(color));
    }

    /// <summary>
    /// <see cref="DrawingHandleBase.DrawPrimitives(DrawPrimitiveTopology, ReadOnlySpan{Vector2}, Color)"/> converts
    /// its color from sRGB to linear, while <see cref="DrawingHandleBase.DrawRect(UIBox2, Color, bool)"/> uses it as given.
    /// Undo the conversion so rounded boxes match flat ones, instead of coming out darker.
    /// </summary>
    public static Color PrimitiveColor(Color color)
    {
        return Color.ToSrgb(color);
    }

    private static void AddCorner(Vector2[] vertices, ref int i, Vector2 center, float radius, float startAngle)
    {
        for (var s = 0; s <= CornerSegments; s++)
        {
            var angle = startAngle + MathF.PI / 2 * s / CornerSegments;
            vertices[i++] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }
    }
}
