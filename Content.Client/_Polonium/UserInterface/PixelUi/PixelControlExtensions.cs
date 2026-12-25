using Robust.Client.UserInterface;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// What the controls of a device window need and the engine's controls lack.
/// </summary>
public static class PixelControlExtensions
{
    /// <summary>
    /// Gives a control a new tooltip text. The engine goes on showing the old text for as long as the mouse rests
    /// on the control, so a tooltip that is up is taken down and comes back with the new text.
    /// </summary>
    public static void SetLiveToolTip(this Control control, string? text)
    {
        if (control.ToolTip == text)
            return;

        control.ToolTip = text;
        control.HideTooltip();
    }

    /// <summary>
    /// Shows the hand cursor over a control while a click on it does something and the arrow while it does not.
    /// </summary>
    public static void SetClickable(this Control control, bool clickable)
    {
        var shape = clickable ? Control.CursorShape.Hand : Control.CursorShape.Arrow;
        if (control.DefaultCursorShape != shape)
            control.DefaultCursorShape = shape;
    }
}
