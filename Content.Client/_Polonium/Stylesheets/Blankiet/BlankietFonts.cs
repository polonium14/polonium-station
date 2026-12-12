using Content.Client.Stylesheets.Fonts;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;

namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// Fonts of the Blankiet style: Archivo for the interface and printed headings, Courier Prime for what is typed on paper,
/// Roboto Mono for the figures of the bank.
/// </summary>
public static class BlankietFonts
{
    private const string Regular = "/Fonts/_Polonium/Archivo/Archivo-Regular.ttf";
    private const string SemiBold = "/Fonts/_Polonium/Archivo/Archivo-SemiBold.ttf";
    private const string ExtraBold = "/Fonts/_Polonium/Archivo/Archivo-ExtraBold.ttf";
    private const string Typed = "/Fonts/_Polonium/CourierPrime/CourierPrime-Bold.ttf";
    private const string Figure = "/Fonts/RobotoMono/RobotoMono-Regular.ttf";

    public const int SmallSize = 10;
    public const int TextSize = 12;
    public const int TitleSize = 16;
    public const int AmountSize = 24;

    public static Font Text(IResourceCache cache, int size = TextSize) => Get(cache, Regular, size);

    public static Font Strong(IResourceCache cache, int size = TextSize) => Get(cache, SemiBold, size);

    public static Font Heavy(IResourceCache cache, int size) => Get(cache, ExtraBold, size);

    public static Font Mono(IResourceCache cache, int size = TextSize) => Get(cache, Typed, size);

    /// <summary>Amounts and account numbers of the bank, with digits of equal width so columns line up.</summary>
    public static Font Figures(IResourceCache cache, int size = TextSize) => Get(cache, Figure, size);

    // Noto Sans covers glyphs these fonts lack, such as Cyrillic in player names.
    private static Font Get(IResourceCache cache, string path, int size)
    {
        return PoloniumFonts.GetFontWithFallback(cache, path, size);
    }
}
