using Robust.Client.Graphics;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// An icon on the face of a <see cref="PixelKey"/>. Added as a child of the key, it sinks together with it.
/// </summary>
public sealed class PixelKeyIcon : Control
{
    public Texture? Texture;
    public UIBox2 Region;
    public Color Color = Color.White;

    public PixelKeyIcon()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Texture == null || Parent is not PixelKey key)
            return;

        var canvas = new PixelCanvas(handle, UIScale);
        var width = PixelSize.X / canvas.Scale;
        var height = PixelSize.Y / canvas.Scale;
        var color = key.Off ? Color.WithAlpha(Color.A * PixelKey.DisabledAlpha) : Color;
        var x = (width - (int) Region.Width) / 2;
        var y = PixelKey.FaceTop(key.Sunk) + (PixelKey.FaceHeight(height) - (int) Region.Height + 1) / 2;
        canvas.Region(Texture, Region, x, y, color);
    }
}
