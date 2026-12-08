using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.UserInterface.Controls;

/// <summary>
/// A <see cref="LineEdit"/> that a stylesheet can draw differently while it has keyboard focus.
/// The engine's line edit has no style pseudo class for focus, so the Blankiet style uses this one.
/// </summary>
public sealed class BlankietLineEdit : LineEdit
{
    public const string StylePseudoClassFocus = "focus";

    protected override void KeyboardFocusEntered()
    {
        base.KeyboardFocusEntered();
        AddStylePseudoClass(StylePseudoClassFocus);
    }

    protected override void KeyboardFocusExited()
    {
        base.KeyboardFocusExited();
        RemoveStylePseudoClass(StylePseudoClassFocus);
    }
}
