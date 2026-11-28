using System.Text;
using Content.Client.Resources;
using Content.Client.Stylesheets.Fonts;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// A font together with the size of its own pixels, measured in art pixels.
/// </summary>
/// <param name="Scale">How many art pixels one pixel of the font covers.</param>
/// <param name="CapTop">Rows between the top of a text line and the top of a capital letter.</param>
/// <param name="CapHeight">Height of a capital letter in font pixels.</param>
public readonly record struct PixelFont(Font Font, float Scale, int CapTop, int CapHeight)
{
    private const string Ellipsis = "…";

    private const string Tiny5Path = "/Fonts/_Polonium/Tiny5/Tiny5-Regular.ttf";
    private const string Jersey10Path = "/Fonts/_Polonium/Jersey10/Jersey10-Regular.ttf";
    private const string Jersey15Path = "/Fonts/_Polonium/Jersey15/Jersey15-Regular.ttf";
    private const string PlainPath = "/Fonts/Atkinson/AtkinsonHyperlegibleNext-Regular.ttf";

    /// <summary>
    /// The font of captions on device bodies and keys.
    /// Tiny5 is drawn on an 8 pixel em. The engine renders 4/3 pixels per point, so that is size 6.
    /// </summary>
    public static PixelFont Tiny5(IResourceCache cache)
    {
        return new PixelFont(cache.GetFont(Tiny5Path, 6), 1f, 2, 5);
    }

    /// <summary>
    /// The coarser drawing of the screen font, see <see cref="PixelJersey"/>.
    /// Jersey 10 is drawn on a 56/3 pixel em, which is size 14.
    /// </summary>
    public static PixelFont Jersey10(IResourceCache cache)
    {
        return new PixelFont(cache.GetFont(Jersey10Path, 14), 1f, 5, 10);
    }

    /// <summary>
    /// The finer drawing of the screen font, see <see cref="PixelJersey"/>.
    /// Jersey 15 is drawn on a 27 pixel em, which is size 27 at three quarters of the engine's scale.
    /// </summary>
    public static PixelFont Jersey15(IResourceCache cache)
    {
        return new PixelFont(cache.GetFont(Jersey15Path, 27), 0.75f, 6, 15);
    }

    /// <summary>
    /// The usual text font of the game, at its usual size when one art pixel covers two screen pixels. Its glyphs are
    /// not built from whole pixels, so it has to be measured with the pixel scale it is drawn at.
    /// </summary>
    public static PixelFont Plain(IResourceCache cache)
    {
        return new PixelFont(PoloniumFonts.GetFontWithFallback(cache, PlainPath, 12), 0.5f, 7, 11);
    }

    /// <summary>
    /// Width of the text, including the empty column after the last glyph. It is in art pixels, or in screen pixels
    /// when <paramref name="pixelScale"/> says how many of them one art pixel covers.
    /// </summary>
    public int Measure(ReadOnlySpan<char> text, int pixelScale = 1)
    {
        var scale = Scale * pixelScale;
        var width = 0;
        while (!text.IsEmpty)
        {
            text = text[Decode(text, out var rune)..];
            width += Font.GetCharMetrics(rune, scale)?.Advance ?? 0;
        }

        return width;
    }

    /// <summary>
    /// Width of the empty column after a glyph, in the units of <see cref="Measure"/>.
    /// </summary>
    public int Trail(int pixelScale = 1)
    {
        return Math.Max(1, (int) (Scale * pixelScale));
    }

    /// <summary>
    /// Width of the text as it is seen, without the empty column after its last glyph. In the units of <see cref="Measure"/>.
    /// </summary>
    public int Width(ReadOnlySpan<char> text, int pixelScale = 1)
    {
        return Math.Max(0, Measure(text, pixelScale) - Trail(pixelScale));
    }

    /// <summary>
    /// How many characters from the start of the text fit into the given width, which is in the units of <see cref="Measure"/>.
    /// </summary>
    public int Fit(ReadOnlySpan<char> text, int width, int pixelScale = 1)
    {
        var scale = Scale * pixelScale;
        var trail = Trail(pixelScale);
        var used = 0;
        var count = 0;
        while (count < text.Length)
        {
            var length = Decode(text[count..], out var rune);
            var advance = Font.GetCharMetrics(rune, scale)?.Advance ?? 0;
            if (used + advance - trail > width)
                break;

            used += advance;
            count += length;
        }

        return count;
    }

    /// <summary>
    /// The text itself when it fits into the given width, otherwise its start with an ellipsis.
    /// The width is in the units of <see cref="Measure"/>.
    /// </summary>
    public string Ellipsize(string text, int width, int pixelScale = 1)
    {
        if (Width(text, pixelScale) <= width)
            return text;

        var kept = Fit(text, width - Measure(Ellipsis, pixelScale), pixelScale);
        return text.Substring(0, kept).TrimEnd() + Ellipsis;
    }

    private static int Decode(ReadOnlySpan<char> text, out Rune rune)
    {
        if (Rune.TryCreate(text[0], out rune))
            return 1;

        if (text.Length > 1 && Rune.TryCreate(text[0], text[1], out rune))
            return 2;

        rune = Rune.ReplacementChar;
        return 1;
    }
}
