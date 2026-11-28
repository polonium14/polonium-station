namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// Calculations the device windows share: rounding to art pixels and the motion of handles and stepped animations.
/// </summary>
public static class PixelMath
{
    /// <summary>
    /// The animations of a device move in steps, this many a second.
    /// </summary>
    public const float FrameRate = 8f;

    /// <summary>
    /// Rounds the way the pictures were drawn: a half always goes up.
    /// </summary>
    public static int Round(float value)
    {
        return (int) MathF.Floor(value + 0.5f);
    }

    /// <summary>
    /// Which step of an animation is on show after the given time.
    /// </summary>
    public static int Frame(float seconds)
    {
        return (int) MathF.Floor(seconds * FrameRate);
    }

    /// <summary>
    /// Smooth travel of a handle from 0 to 1.
    /// </summary>
    public static float Ease(float t)
    {
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// The inverse of <see cref="Ease"/>.
    /// </summary>
    public static float Unease(float y)
    {
        return 0.5f - MathF.Sin(MathF.Asin(1f - 2f * y) / 3f);
    }

    /// <summary>
    /// Rounds a value between 0 and 1 to one of a few even steps, so that a change is never a flicker.
    /// </summary>
    public static float Steps(float value, int count)
    {
        return MathF.Round(Math.Clamp(value, 0f, 1f) * count) / count;
    }

    /// <summary>
    /// How high a parabola from <paramref name="start"/> to <paramref name="end"/> must bow so that its top reaches <paramref name="apex"/>.
    /// </summary>
    public static float ArcHeight(float start, float apex, float end)
    {
        var span = end - start;
        var lift = span + 2f * (start - apex);
        return (lift + MathF.Sqrt(lift * lift - span * span)) / 4f;
    }
}
