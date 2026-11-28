using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// A round key in its ring, cut from the device's own atlas: a cap that sinks and a pictogram on it.
/// Without a pictogram it serves as a plain round part that is pressed, such as a selector knob.
/// </summary>
public sealed class PixelRoundKey : PixelButton
{
    public Texture? Atlas;

    /// <summary>
    /// The picture of the raised key in the atlas.
    /// </summary>
    public UIBox2 Face;

    /// <summary>
    /// The picture of the pressed key in the atlas.
    /// </summary>
    public UIBox2 FaceDown;

    /// <summary>
    /// The white pictogram in the atlas, painted in one of the three colours below.
    /// </summary>
    public UIBox2? Icon;

    public Color Print = Color.FromHex("#f2f2f2");
    public Color DisabledPrint = Color.FromHex("#707070");

    /// <summary>
    /// Colour of the pictogram while the key is latched.
    /// </summary>
    public Color LitPrint = Color.FromHex("#44ff00");

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Atlas == null)
            return;

        var canvas = new PixelCanvas(handle, UIScale);
        canvas.Region(Atlas, Sunk ? FaceDown : Face, 0, 0);
        if (Icon is not { } icon)
            return;

        var center = PixelSize.X / canvas.Scale / 2;
        var color = Latched ? LitPrint : Disabled ? DisabledPrint : Print;
        canvas.Region(Atlas, icon, center - ((int) icon.Width - 1) / 2, center - ((int) icon.Height - 1) / 2 + (Sunk ? 1 : 0), color);
    }

    protected override bool HasPoint(Vector2 point)
    {
        var radius = Size.X / 2f;
        return (point - new Vector2(radius)).LengthSquared() <= radius * radius;
    }
}
