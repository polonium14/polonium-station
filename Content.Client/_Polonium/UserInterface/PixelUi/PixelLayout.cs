using System.Numerics;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// The grid every pixel-art window is laid out on. Its unit is the art pixel: one texel of a texture,
/// shown as a whole number of screen pixels so that nothing is ever blurred or uneven.
/// </summary>
public static class PixelLayout
{
    private const float BaseScale = 2f;

    // The engine cuts a control's position and size down to whole screen pixels. Without a little slack
    // float error costs a row or a column at interface scales such as 125 %.
    private const float Slack = 0.25f;

    /// <summary>
    /// How many screen pixels one art pixel covers at the given interface scale.
    /// </summary>
    public static int GetScale(float uiScale)
    {
        return Math.Max(1, (int) MathF.Round(BaseScale * uiScale));
    }

    /// <summary>
    /// Size of one art pixel in the units controls are measured and placed with.
    /// </summary>
    public static float GetUnit(float uiScale)
    {
        return GetScale(uiScale) / uiScale;
    }

    /// <summary>
    /// A box given in art pixels, placed so that it covers exactly those pixels on the screen.
    /// </summary>
    public static UIBox2 Box(float uiScale, float left, float top, float width, float height)
    {
        var scale = GetScale(uiScale);
        return UIBox2.FromDimensions(
            Snap(left * scale) / uiScale,
            Snap(top * scale) / uiScale,
            Snap(width * scale) / uiScale,
            Snap(height * scale) / uiScale);
    }

    /// <inheritdoc cref="Box(float,float,float,float,float)"/>
    public static UIBox2 Box(float uiScale, UIBox2i art)
    {
        return Box(uiScale, art.Left, art.Top, art.Width, art.Height);
    }

    /// <summary>
    /// A square box around a centre pixel that reaches <paramref name="radius"/> art pixels to every side.
    /// </summary>
    public static UIBox2i Around(int centerX, int centerY, int radius)
    {
        return UIBox2i.FromDimensions(centerX - radius, centerY - radius, radius * 2 + 1, radius * 2 + 1);
    }

    /// <summary>
    /// The art pixel under a point given in screen pixels, as mouse events report it in their pixel positions.
    /// </summary>
    public static Vector2i PixelToArt(float uiScale, Vector2 pixel)
    {
        var scale = GetScale(uiScale);
        return new Vector2i((int) MathF.Floor(pixel.X / scale), (int) MathF.Floor(pixel.Y / scale));
    }

    /// <summary>
    /// The art pixel under a point given in the units of a control's size, as <c>HasPoint</c> gets it.
    /// </summary>
    public static Vector2i PointToArt(float uiScale, Vector2 point)
    {
        return PixelToArt(uiScale, point * uiScale);
    }

    private static float Snap(float pixels)
    {
        return pixels < 0f ? pixels - Slack : pixels + Slack;
    }
}
