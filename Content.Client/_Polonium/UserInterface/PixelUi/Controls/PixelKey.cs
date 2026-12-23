using Robust.Client.Graphics;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// A physical key of any size drawn from a two-frame skin (raised, pressed), see <see cref="PixelKit.KeyLight"/>.
/// It sinks by one art pixel while held. The face carries a text, or a <see cref="PixelKeyIcon"/> added as a child.
/// </summary>
public sealed class PixelKey : PixelButton
{
    internal const float DisabledAlpha = 0.4f;

    private const int FrameWidth = 7;
    private const int FrameHeight = 8;
    private const int MarginLeft = 2;
    private const int MarginTop = 3;
    private const int MarginRight = 2;
    private const int MarginBottom = 4;
    private const int FaceInset = 2;
    private const int LineGap = 4;
    private const int LampSize = 2;

    private static readonly Color DisabledSkin = Color.FromHex("#c4c4c4");
    private static readonly UIBox2 RaisedFrame = UIBox2.FromDimensions(0f, 0f, FrameWidth, FrameHeight);
    private static readonly UIBox2 PressedFrame = UIBox2.FromDimensions(FrameWidth, 0f, FrameWidth, FrameHeight);

    private readonly List<(int Start, int Length, int Width)> _lines = new();
    private string _text = string.Empty;
    private int _wrappedWidth = -1;

    public Texture? Skin;
    public PixelFont Font;
    public Color TextColor = Color.FromHex("#2b2b2b");
    public Color LampOn = Color.FromHex("#30f050");
    public Color LampOff = Color.FromHex("#645951");

    /// <summary>
    /// Whether the key carries an indicator lamp and whether it is lit. Null means no lamp.
    /// </summary>
    public bool? Lamp;

    /// <summary>
    /// Keeps the key down while the mode it switches is on.
    /// </summary>
    public bool Latched;

    /// <summary>
    /// Written on the face. A text too long for one line is split in two at the space nearest to its middle.
    /// </summary>
    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            _wrappedWidth = -1;
        }
    }

    /// <summary>
    /// Whether the key is drawn pushed in.
    /// </summary>
    internal bool Sunk => Latched || Held;

    /// <summary>
    /// Whether the key is drawn switched off: disabled and not held down by a mode that is on.
    /// </summary>
    internal bool Off => Disabled && !Latched;

    /// <summary>
    /// The row on which the face of a key starts, which is one lower while the key is pushed in.
    /// </summary>
    internal static int FaceTop(bool sunk)
    {
        return sunk ? 2 : 1;
    }

    /// <summary>
    /// Height of the face of a key that is <paramref name="height"/> art pixels tall.
    /// </summary>
    internal static int FaceHeight(int height)
    {
        return height - 4;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Skin == null)
            return;

        var canvas = new PixelCanvas(handle, UIScale);
        var width = PixelSize.X / canvas.Scale;
        var height = PixelSize.Y / canvas.Scale;
        if (width <= MarginLeft + MarginRight || height < FrameHeight)
            return;

        canvas.NineSlice(Skin, Sunk ? PressedFrame : RaisedFrame, MarginLeft, MarginTop, MarginRight, MarginBottom, 0, 0, width, height, Off ? DisabledSkin : null);

        var faceTop = FaceTop(Sunk);
        if (Lamp is { } lit)
            canvas.Rect(width - 3 - LampSize, faceTop + 2, LampSize, LampSize, lit ? LampOn : LampOff);

        if (_text.Length > 0 && Font.Font != null)
            DrawText(canvas, width, faceTop, FaceHeight(height));
    }

    private void DrawText(PixelCanvas canvas, int width, int faceTop, int faceHeight)
    {
        var faceWidth = width - FaceInset * 2;
        if (_wrappedWidth != faceWidth)
            Wrap(faceWidth);

        var color = Off ? TextColor.WithAlpha(TextColor.A * DisabledAlpha) : TextColor;
        var block = _lines.Count * Font.CapHeight + (_lines.Count - 1) * LineGap;
        var capTop = faceTop + (faceHeight - block + 1) / 2;

        // A lamp takes the right end of the face, so the text moves left to stay clear of it.
        var shift = Lamp == null ? 0 : LampSize;
        foreach (var (start, length, lineWidth) in _lines)
        {
            canvas.TextAtCaps(Font, (width - lineWidth) / 2 - shift, capTop, _text.AsSpan(start, length), color);
            capTop += Font.CapHeight + LineGap;
        }
    }

    private void Wrap(int width)
    {
        _wrappedWidth = width;
        _lines.Clear();

        var text = _text.AsSpan();
        var full = Font.Width(text);
        var split = -1;
        if (full > width)
        {
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ' && (split < 0 || Math.Abs(i - text.Length / 2) < Math.Abs(split - text.Length / 2)))
                    split = i;
            }
        }

        if (split < 0)
        {
            _lines.Add((0, text.Length, full));
            return;
        }

        _lines.Add((0, split, Font.Width(text[..split])));
        _lines.Add((split + 1, text.Length - split - 1, Font.Width(text[(split + 1)..])));
    }
}
