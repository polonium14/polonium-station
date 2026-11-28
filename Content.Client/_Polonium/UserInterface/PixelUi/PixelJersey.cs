using Robust.Client.ResourceManagement;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// A pixel font at a size at which its own pixels cover a whole number of screen pixels.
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

/// <summary>
/// Jersey, the font of device screens and of the names on keys. It exists in two drawings, and each is used
/// only at the interface scales where its own pixels land on whole screen pixels.
/// </summary>
public sealed class PixelJersey
{
    private const int CoarseLine = 20;
    private const int FineLine = 27;

    public readonly PixelFont Coarse;
    public readonly PixelFont Fine;

    public PixelJersey(IResourceCache cache)
    {
        Coarse = PixelFont.Jersey10(cache);
        Fine = PixelFont.Jersey15(cache);
    }

    /// <summary>
    /// The drawing for running text, half an art pixel per font pixel wherever the scale allows it.
    /// </summary>
    /// <param name="scale">Screen pixels per art pixel.</param>
    public PixelFace Face(int scale)
    {
        if (scale % 2 != 0 && scale % 3 == 0)
            return new PixelFace(Fine, scale / 3, FineLine);

        return new PixelFace(Coarse, Math.Max(1, scale / 2), CoarseLine);
    }

    /// <summary>
    /// The drawing for a large readout, one art pixel per font pixel.
    /// </summary>
    /// <param name="scale">Screen pixels per art pixel.</param>
    public PixelFace Large(int scale)
    {
        return new PixelFace(Coarse, scale, CoarseLine);
    }
}
