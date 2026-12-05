using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.UserInterface.Controls;

/// <summary>
/// A decorative barcode drawn from a number, so each printed document gets its own pattern.
/// It encodes nothing and is not meant to be scanned.
/// </summary>
public sealed class Barcode : Control
{
    /// <summary>
    /// Number the bar pattern is derived from, usually the document number.
    /// </summary>
    public int Seed { get; set; }

    public Color BarColor { get; set; } = Color.Black;

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var unit = MathF.Max(1, MathF.Round(UIScale));
        var state = (uint) Seed * 2654435761u + 1;
        var x = 0f;
        while (true)
        {
            state = state * 1664525u + 1013904223u;
            var bar = (1 + (state >> 16) % 3) * unit;
            var gap = (1 + (state >> 24) % 3) * unit;
            if (x + bar > PixelSize.X)
                break;

            handle.DrawRect(new UIBox2(x, 0, x + bar, PixelSize.Y), BarColor);
            x += bar + gap;
        }
    }
}
