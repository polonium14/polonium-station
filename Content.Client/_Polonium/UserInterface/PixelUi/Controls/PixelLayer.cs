using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// A part of the device that its window paints on top of other parts. Whatever is painted outside the control is cut off,
/// which is how things slide behind an edge of the device.
/// </summary>
public sealed class PixelLayer : Control
{
    private readonly Action<PixelCanvas> _paint;

    /// <summary>
    /// Where the coordinates of the painter start, in art pixels from the corner of the layer.
    /// It lets the window paint in its own coordinates wherever the layer stands.
    /// </summary>
    public Vector2i Origin;

    /// <param name="paint">Paints the layer. Its canvas starts at <see cref="Origin"/>.</param>
    public PixelLayer(Action<PixelCanvas> paint)
    {
        _paint = paint;
        RectClipContent = true;
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (PixelSize.X > 0 && PixelSize.Y > 0)
            _paint(new PixelCanvas(handle, UIScale).Offset(Origin.X, Origin.Y));
    }
}
