namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// A font at the size it has on a device screen, where its own pixels cover a whole number of screen pixels.
/// </summary>
/// <param name="Dot">Screen pixels per pixel of the font.</param>
/// <param name="Line">Height of a text line in font pixels.</param>
public readonly record struct PixelFace(PixelFont Font, int Dot, int Line)
{
    /// <summary>
    /// The scale to draw the font with.
    /// </summary>
    public float DrawScale => Font.Scale * Dot;

    /// <summary>
    /// Width in screen pixels, without the empty column after the last glyph.
    /// </summary>
    public int Width(ReadOnlySpan<char> text)
    {
        // The screens were laid out with one measured unit taken off for every face, the plain text face
        // of the lathe included, which is why this does not go through PixelFont.Width.
        return text.IsEmpty ? 0 : (Font.Measure(text) - 1) * Dot;
    }

    /// <summary>
    /// How many characters from the start of the text fit into the given number of screen pixels.
    /// </summary>
    public int Fit(ReadOnlySpan<char> text, int pixels)
    {
        return Font.Fit(text, pixels / Dot);
    }

    /// <summary>
    /// The text itself when it fits into the given number of screen pixels, otherwise its start with an ellipsis.
    /// For a pixel font only, whose pixels are what <see cref="PixelFont.Measure"/> counts.
    /// </summary>
    public string Ellipsize(string text, int pixels)
    {
        return Font.Ellipsize(text, pixels / Dot);
    }
}
