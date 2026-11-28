using Robust.Client.Graphics;

namespace Content.Client._Polonium.UserInterface.PixelUi;

// Ready-made parts of a device that are painted from plain colours instead of a texture.
public readonly partial struct PixelCanvas
{
    private const int DigitWidth = 8;
    private const int DigitHeight = 14;
    private const int DigitAdvance = 11;
    private const int ColonAdvance = 5;
    private const int GhostDigit = 10;
    private const int ColonCell = 11;

    /// <summary>
    /// Fills a rectangle and gives it an outline one art pixel wide.
    /// </summary>
    public void OutlinedRect(int x, int y, int width, int height, Color outline, Color fill)
    {
        Rect(x, y, width, height, outline);
        Rect(x + 1, y + 1, width - 2, height - 2, fill);
    }

    /// <summary>
    /// A soft halo around a lit square lamp: three rings fading outwards, the outer ones without corners.
    /// </summary>
    public void Glow(int x, int y, int size, Color color, float alpha)
    {
        var outer = color.WithAlpha(alpha * 0.3f);
        Rect(x - 3, y + 1, size + 6, size - 2, outer);
        Rect(x + 1, y - 3, size - 2, size + 6, outer);
        var middle = color.WithAlpha(alpha * 0.5f);
        Rect(x - 2, y, size + 4, size, middle);
        Rect(x, y - 2, size, size + 4, middle);
        Rect(x - 1, y - 1, size + 2, size + 2, color.WithAlpha(alpha));
    }

    /// <summary>
    /// A solid arrowhead that points up or down, one art pixel wide at its tip.
    /// </summary>
    public void Arrow(int centerX, int y, bool up, Color color, int rows)
    {
        for (var i = 0; i < rows; i++)
        {
            var half = up ? i : rows - 1 - i;
            Rect(centerX - half, y + i, 1 + 2 * half, 1, color);
        }
    }

    /// <summary>
    /// A square key seen from the front. Its face sinks by one art pixel while it is held and the method returns that depth,
    /// so that the caller can sink the sign on the key with it.
    /// </summary>
    public int FlatKey(int x, int y, int width, int height, Color outline, Color face, Color high, Color low, bool down)
    {
        var depth = down ? 1 : 0;
        Rect(x, y, width, height, outline);
        Rect(x + 1, y + 1 + depth, width - 2, height - 3, face);
        Rect(x + 1, y + 1 + depth, width - 2, 1, high);
        if (!down)
            Rect(x + 1, y + height - 2, width - 2, 1, low);

        return depth;
    }

    /// <summary>
    /// Draws a seven-segment readout from a strip of white digit cells. Unlit segments stay visible in the ghost colour.
    /// </summary>
    /// <param name="cells">The strip of cells, see <see cref="PixelKit.Segments"/>.</param>
    public void Segments(Texture cells, int x, int y, ReadOnlySpan<char> text, Color lit, Color ghost)
    {
        foreach (var character in text)
        {
            if (character == ':')
            {
                Region(cells, Cell(ColonCell), x - 2, y, lit);
                x += ColonAdvance;
                continue;
            }

            Region(cells, Cell(GhostDigit), x, y, ghost);
            if (character is >= '0' and <= '9')
                Region(cells, Cell(character - '0'), x, y, lit);

            x += DigitAdvance;
        }
    }

    private static UIBox2 Cell(int index)
    {
        return UIBox2.FromDimensions(index * DigitWidth, 0f, DigitWidth, DigitHeight);
    }
}
