using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.GunDeathmatch.UI;

/// <summary>
/// A picture as tall as a line of the text around it. Its pixels are only made smaller when it would not fit.
/// </summary>
public abstract class KillFeedPicture : Control
{
    /// <summary>
    /// Free space on both sides, in the pixels of the picture.
    /// </summary>
    protected virtual float Gap => 2f;

    /// <summary>
    /// Letters sit in the lower part of a line, and the picture follows them.
    /// </summary>
    protected virtual float Drop => 2f;

    /// <summary>
    /// How much taller than the text the picture may be.
    /// </summary>
    protected virtual float Rise => 0f;

    protected abstract Vector2i PictureSize { get; }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var height = GetLineHeight();
        return new Vector2((PictureSize.X + 2 * Gap) * GetScale(height), height + Rise * UIScale) / UIScale;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var size = PictureSize * GetScale(GetLineHeight());
        var corner = (PixelSize - size) / 2;
        DrawPicture(handle, UIBox2.FromDimensions(new Vector2(MathF.Floor(corner.X), MathF.Floor(corner.Y + Drop * UIScale)), size));
    }

    protected abstract void DrawPicture(DrawingHandleScreen handle, UIBox2 box);

    private float GetLineHeight()
    {
        var font = Parent != null && Parent.TryGetStyleProperty<Font>(Label.StylePropertyFont, out var parentFont)
            ? parentFont
            : UserInterfaceManager.ThemeDefaults.DefaultFont;

        return font.GetLineHeight(UIScale);
    }

    private float GetScale(float height)
    {
        return MathF.Min(MathF.Max(MathF.Floor(UIScale), 1f), height / Math.Max(PictureSize.Y, 1));
    }
}
