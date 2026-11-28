using System.Numerics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Polonium.UserInterface.PixelUi.Controls;

/// <summary>
/// The grip of a lever or a slider. While the player holds it, it reports how far the pointer has travelled
/// from where it was grabbed. The window moves the part and paints it.
/// </summary>
public sealed class PixelGrip : Control
{
    private Vector2 _start;

    /// <summary>
    /// Whether the player holds the grip right now.
    /// </summary>
    public bool Grabbed { get; private set; }

    /// <summary>
    /// Raised when the player takes hold of the grip.
    /// </summary>
    public event Action? OnGrab;

    /// <summary>
    /// Raised as the pointer moves with the grip held. It carries the travel in art pixels.
    /// </summary>
    public event Action<Vector2>? OnDrag;

    /// <summary>
    /// Raised when the player lets go of the grip.
    /// </summary>
    public event Action? OnRelease;

    public PixelGrip()
    {
        MouseFilter = MouseFilterMode.Stop;
        DefaultCursorShape = CursorShape.Hand;
    }

    /// <summary>
    /// Takes the grip out of the player's hand without counting it as a release.
    /// </summary>
    public void Drop()
    {
        Grabbed = false;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _start = args.RelativePixelPosition;
        Grabbed = true;
        OnGrab?.Invoke();
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        if (Grabbed)
            OnDrag?.Invoke((args.RelativePixelPosition - _start) / PixelLayout.GetScale(UIScale));
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick || !Grabbed)
            return;

        Grabbed = false;
        OnRelease?.Invoke();
    }
}
