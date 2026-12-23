using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// Draws pixel art inside a control. Coordinates are art pixels, see <see cref="PixelLayout"/>.
/// </summary>
public readonly partial struct PixelCanvas
{
    private readonly int _originX;
    private readonly int _originY;

    /// <summary>
    /// The handle the canvas draws with, for the rare thing it has no method for.
    /// </summary>
    public readonly DrawingHandleScreen Handle;

    /// <summary>
    /// Screen pixels per art pixel.
    /// </summary>
    public readonly int Scale;

    public PixelCanvas(DrawingHandleScreen handle, float uiScale) : this(handle, PixelLayout.GetScale(uiScale), 0, 0)
    {
    }

    private PixelCanvas(DrawingHandleScreen handle, int scale, int originX, int originY)
    {
        Handle = handle;
        Scale = scale;
        _originX = originX;
        _originY = originY;
    }

    /// <summary>
    /// A canvas whose coordinates start at the given point of this one, for a part that is drawn
    /// in its own coordinates wherever it stands.
    /// </summary>
    public PixelCanvas Offset(int x, int y)
    {
        return new PixelCanvas(Handle, Scale, _originX + x, _originY + y);
    }

    /// <summary>
    /// Fills a rectangle with one colour.
    /// </summary>
    public void Rect(int x, int y, int width, int height, Color color)
    {
        if (width > 0 && height > 0)
            Handle.DrawRect(Area(x, y, width, height), color);
    }

    /// <summary>
    /// Draws a whole texture, one texel per art pixel.
    /// </summary>
    public void Texture(Texture texture, int x, int y, Color? modulate = null)
    {
        Handle.DrawTextureRect(texture, Area(x, y, texture.Width, texture.Height), modulate);
    }

    /// <summary>
    /// Draws a part of a texture, one texel per art pixel.
    /// </summary>
    public void Region(Texture texture, UIBox2 source, int x, int y, Color? modulate = null)
    {
        Stretch(texture, source, x, y, (int) source.Width, (int) source.Height, modulate);
    }

    /// <summary>
    /// Draws a part of a texture stretched over the given size in art pixels.
    /// </summary>
    public void Stretch(Texture texture, UIBox2 source, int x, int y, int width, int height, Color? modulate = null)
    {
        if (width > 0 && height > 0)
            Handle.DrawTextureRectRegion(texture, Area(x, y, width, height), source, modulate);
    }

    /// <summary>
    /// Draws a frame of any size from a part of a texture: the corners keep their size, the edges and the middle stretch.
    /// </summary>
    public void NineSlice(Texture texture, UIBox2 frame, int left, int top, int right, int bottom, int x, int y, int width, int height, Color? modulate = null)
    {
        for (var row = 0; row < 3; row++)
        {
            var (sourceY, sourceHeight, offsetY, sliceHeight) = Slice(row, top, bottom, (int) frame.Height, height);
            for (var column = 0; column < 3; column++)
            {
                var (sourceX, sourceWidth, offsetX, sliceWidth) = Slice(column, left, right, (int) frame.Width, width);
                var source = UIBox2.FromDimensions(frame.Left + sourceX, frame.Top + sourceY, sourceWidth, sourceHeight);
                Stretch(texture, source, x + offsetX, y + offsetY, sliceWidth, sliceHeight, modulate);
            }
        }
    }

    /// <summary>
    /// Draws one line of text with the top left corner of its line at the given point.
    /// </summary>
    public void Text(PixelFont font, int x, int y, ReadOnlySpan<char> text, Color color)
    {
        Handle.DrawString(font.Font, Point(x, y), text, font.Scale * Scale, color);
    }

    /// <summary>
    /// Draws one line of text with the tops of its capital letters on the given row.
    /// </summary>
    public void TextAtCaps(PixelFont font, int x, int capTop, ReadOnlySpan<char> text, Color color)
    {
        Text(font, x, capTop - font.CapTop, text, color);
    }

    /// <summary>
    /// Draws an entity's sprite centred on the given point.
    /// </summary>
    /// <param name="spriteScale">Art pixels per pixel of the sprite, separately across and down.</param>
    /// <param name="turn">How far the sprite is turned clockwise.</param>
    public void Entity(EntityUid uid, SpriteComponent sprite, int centerX, int centerY, Vector2 spriteScale, Direction direction = Direction.South, Angle turn = default)
    {
        Handle.DrawEntity(uid, Point(centerX, centerY), spriteScale * Scale, -turn, overrideDirection: direction, sprite: sprite);
    }

    /// <summary>
    /// Draws a line one art pixel wide. A thick line is drawn with a plus-shaped brush three art pixels across.
    /// </summary>
    public void Line(int x0, int y0, int x1, int y1, Color color, bool thick = false)
    {
        var deltaX = Math.Abs(x1 - x0);
        var deltaY = -Math.Abs(y1 - y0);
        var stepX = x0 < x1 ? 1 : -1;
        var stepY = y0 < y1 ? 1 : -1;
        var error = deltaX + deltaY;
        while (true)
        {
            if (thick)
            {
                Rect(x0 - 1, y0, 3, 1, color);
                Rect(x0, y0 - 1, 1, 3, color);
            }
            else
            {
                Rect(x0, y0, 1, 1, color);
            }

            if (x0 == x1 && y0 == y1)
                break;

            var doubled = 2 * error;
            if (doubled >= deltaY)
            {
                error += deltaY;
                x0 += stepX;
            }

            if (doubled <= deltaX)
            {
                error += deltaX;
                y0 += stepY;
            }
        }
    }

    private static (int SourceStart, int SourceSize, int Start, int Size) Slice(int index, int near, int far, int source, int size)
    {
        return index switch
        {
            0 => (0, near, 0, near),
            1 => (near, source - near - far, near, size - near - far),
            _ => (source - far, far, size - far, far),
        };
    }

    private Vector2 Point(int x, int y)
    {
        return new Vector2((x + _originX) * Scale, (y + _originY) * Scale);
    }

    private UIBox2 Area(int x, int y, int width, int height)
    {
        return UIBox2.FromDimensions((x + _originX) * Scale, (y + _originY) * Scale, width * Scale, height * Scale);
    }
}
