using System.Text;
using Content.Client._Polonium.UserInterface.PixelUi;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;

namespace Content.Client._Polonium.Lathe.UI;

/// <summary>
/// The typefaces of the console: the game's standard font on its screen, Jersey in the screen's header, on the amount
/// readout, on paper and on the name plate.
/// </summary>
public sealed class LatheScreenFont
{
    private const string TextPath = "/Fonts/NotoSans/NotoSans-Regular.ttf";
    private const int TextSize = 10;

    private readonly Font _text;

    public readonly PixelJersey Jersey;

    public LatheScreenFont(IResourceCache cache)
    {
        _text = cache.GetFont(TextPath, TextSize);
        Jersey = new PixelJersey(cache);
    }

    /// <summary>
    /// The standard font at the size of the text on the screen.
    /// </summary>
    /// <param name="scale">Screen pixels per art pixel.</param>
    public PixelFace Text(int scale)
    {
        var size = scale / 2f;
        var capital = _text.GetCharMetrics(new Rune('H'), size);
        var capHeight = capital?.Height ?? 0;
        var capTop = _text.GetAscent(size) - (capital?.BearingY ?? 0);
        return new PixelFace(new PixelFont(_text, size, capTop, capHeight), 1, _text.GetHeight(size));
    }
}
