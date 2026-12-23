using Robust.Client.UserInterface;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// An invisible key over a part of the device picture. The window paints the part itself, for example with
/// <see cref="PixelCanvas.FlatKey"/>, and asks this control whether it is held or pointed at.
/// </summary>
public sealed class PixelHotspot : PixelButton
{
    /// <summary>
    /// Raised when the mouse wheel turns over the key: -1 up the list, 1 down the list.
    /// </summary>
    public event Action<int>? OnWheel;

    /// <summary>
    /// Whether the pointer rests on the key without holding it down.
    /// </summary>
    public bool Hovered => DrawMode == DrawModeEnum.Hover;

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);

        if (OnWheel == null || args.Delta.Y == 0)
            return;

        OnWheel(args.Delta.Y > 0 ? -1 : 1);
        args.Handle();
    }
}
