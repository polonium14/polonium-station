using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// The base of everything on a device that is pressed. The cursor is a hand over it for as long as it can be pressed.
/// </summary>
public abstract class PixelButton : BaseButton
{
    /// <summary>
    /// Keeps the button down, and its mark lit, while the mode it switches is on.
    /// </summary>
    public bool Latched;

    public bool Held => DrawMode == DrawModeEnum.Pressed;

    /// <summary>
    /// Whether the button is drawn pushed in.
    /// </summary>
    public bool Sunk => Latched || Held;

    protected PixelButton()
    {
        DefaultCursorShape = CursorShape.Hand;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        this.SetClickable(!Disabled);
    }
}
