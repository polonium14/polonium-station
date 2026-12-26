using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.GunDeathmatch.UI;

/// <summary>
/// The points towards the next level, one cell for each.
/// </summary>
public sealed class GunDeathmatchProgress : Control
{
    private const float Gap = 3f;

    private static readonly Color FilledColor = Color.FromHex("#D8483C");
    private static readonly Color EmptyColor = Color.FromHex("#3A3F47");

    private int _points;
    private int _cost;

    public void SetValue(int points, int cost)
    {
        _points = points;
        _cost = cost;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (_cost <= 0)
            return;

        var gap = Gap * UIScale;
        var width = (PixelWidth - gap * (_cost - 1)) / _cost;

        // The first frame is drawn before the control has a size.
        if (width <= 0)
            return;

        for (var i = 0; i < _cost; i++)
        {
            var left = i * (width + gap);
            handle.DrawRect(UIBox2.FromDimensions(new Vector2(left, 0), new Vector2(width, PixelHeight)), i < _points ? FilledColor : EmptyColor);
        }
    }
}
