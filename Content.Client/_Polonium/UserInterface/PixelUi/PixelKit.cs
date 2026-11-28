using Robust.Shared.Utility;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// The textures every device window may use. Textures of one device live in its own folder
/// under <c>/Textures/_Polonium/Interface/</c>.
/// </summary>
public static class PixelKit
{
    private const string TexturePath = "/Textures/_Polonium/Interface/PixelUi/";

    /// <summary>
    /// Skins for <see cref="Controls.PixelKey"/>: two frames side by side, raised and pressed.
    /// </summary>
    public static readonly ResPath KeyLight = new(TexturePath + "key_light.png");

    /// <inheritdoc cref="KeyLight"/>
    public static readonly ResPath KeyDark = new(TexturePath + "key_dark.png");

    /// <inheritdoc cref="KeyLight"/>
    public static readonly ResPath KeyGreen = new(TexturePath + "key_green.png");

    /// <summary>
    /// Digit cells for <see cref="PixelCanvas.Segments"/>.
    /// </summary>
    public static readonly ResPath Segments = new(TexturePath + "segments.png");
}
