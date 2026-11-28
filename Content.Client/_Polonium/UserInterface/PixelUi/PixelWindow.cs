using System.Numerics;
using Content.Client._Polonium.UserInterface.PixelUi.Controls;
using Content.Client._Polonium.UserInterface.PixelUi.Sprites;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.UserInterface.PixelUi;

/// <summary>
/// The base of a window drawn as the device itself, without the stock frame. It keeps the picture on whole screen
/// pixels at every interface scale, lets the mouse through wherever the device is not and is dragged by its body.
/// </summary>
/// <remarks>
/// A new device window gives the size of its picture in <see cref="ArtSize"/>, adds its controls with
/// <see cref="AddPart{T}"/> or <see cref="AddKey{T}"/>, paints its body in <see cref="DrawDevice"/> and tells
/// in <see cref="IsOnDevice"/> which pixels belong to the device. All coordinates are art pixels, see <see cref="PixelLayout"/>.
/// The ready-made controls are in the <c>Controls</c> folder: keys, an invisible hotspot, a grip to drag, a clipped layer,
/// a paper note and particles. A part that animates is told about <see cref="ReducedMotion"/> by its window.
/// The constructor of this class injects the dependencies of the window that inherits from it as well.
/// An override of <c>FrameUpdate</c> or <c>ExitedTree</c> has to call the base: the motion setting is followed
/// and the graphics memory is released there.
/// </remarks>
// TODO: The picture has a fixed size, so a large device is taller than a 1080p screen at interface scales
// of 175 % and more. Fall back to a smaller pixel scale when the window does not fit the screen.
public abstract partial class PixelWindow : BaseWindow
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IEntityManager _entMan = default!;

    private readonly List<(Control Part, UIBox2i Art)> _parts = new();
    private PixelSpriteMeasurer? _sprites;
    private PixelEntityPainter? _painter;

    /// <summary>
    /// The sounds of the switches. Keys added with <see cref="AddKey{T}"/> click by themselves. A part that is switched
    /// without being a key, such as a knob or a lever, calls <see cref="PixelKeySoundUIController.PlaySwitch"/>,
    /// and a buzzer or another sound of the device itself goes through <see cref="PixelKeySoundUIController.PlaySignal"/>.
    /// </summary>
    protected readonly PixelKeySoundUIController KeySounds;

    protected PixelWindow()
    {
        IoCManager.InjectDependencies(this);

        KeySounds = UserInterfaceManager.GetUIController<PixelKeySoundUIController>();
        ReducedMotion = _cfg.GetCVar(CCVars.ReducedMotion);
        MouseFilter = MouseFilterMode.Stop;
        Resizable = false;
    }

    /// <summary>
    /// Size of the whole picture. A window whose picture changes its size calls <see cref="Control.InvalidateMeasure"/>.
    /// </summary>
    protected abstract Vector2i ArtSize { get; }

    /// <summary>
    /// Whether the player asked for less motion. Animations then stand still or jump to their end.
    /// </summary>
    protected bool ReducedMotion { get; private set; }

    /// <summary>
    /// Measures the sprites of the things the device shows. The window lets it read the pictures before
    /// <see cref="DrawDevice"/> and releases it when it closes.
    /// </summary>
    protected PixelSpriteMeasurer Sprites => _sprites ??= new PixelSpriteMeasurer(_entMan, _clyde);

    /// <summary>
    /// Draws the sprites of the things the device shows. The window releases it when it closes.
    /// </summary>
    protected PixelEntityPainter Painter => _painter ??= new PixelEntityPainter(_entMan, _clyde);

    /// <summary>
    /// Adds a control to the device. Parts added later are drawn over earlier ones.
    /// </summary>
    /// <param name="art">
    /// The place the part keeps on the picture. A part whose place depends on the state of the device
    /// is added without one and placed in <see cref="ArrangeParts"/>.
    /// </param>
    protected T AddPart<T>(T part, UIBox2i? art = null) where T : Control
    {
        AddChild(part);
        if (art is { } place)
            _parts.Add((part, place));

        return part;
    }

    /// <summary>
    /// Adds a key to the device and gives it the sounds of a real switch.
    /// </summary>
    /// <param name="art">The place of the key, see <see cref="AddPart{T}"/>.</param>
    /// <param name="down">The press sound of a key that is built differently from the rest.</param>
    protected T AddKey<T>(T key, UIBox2i? art = null, SoundSpecifier? down = null) where T : BaseButton
    {
        KeySounds.Attach(key, down);
        return AddPart(key, art);
    }

    /// <summary>
    /// Puts a part in its place. Called from <see cref="ArrangeParts"/>.
    /// </summary>
    protected void Place(Control part, UIBox2i art)
    {
        part.Arrange(PixelLayout.Box(UIScale, art));
    }

    /// <summary>
    /// Places the parts that were added without a place. When such a place changes,
    /// the window announces it with <see cref="Control.InvalidateArrange"/>.
    /// </summary>
    protected virtual void ArrangeParts()
    {
    }

    /// <summary>
    /// Whether a point of the picture lies on the device. The mouse passes through everything else to the game.
    /// Asked only about points inside <see cref="ArtSize"/>.
    /// </summary>
    protected abstract bool IsOnDevice(Vector2i art);

    /// <summary>
    /// Paints the device under its parts.
    /// </summary>
    protected abstract void DrawDevice(PixelCanvas canvas);

    /// <summary>
    /// The art pixel under a point given in the units of the window's size, as mouse events report it in their positions.
    /// </summary>
    protected Vector2i ToArt(Vector2 point)
    {
        return PixelLayout.PointToArt(UIScale, point);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        ReducedMotion = _cfg.GetCVar(CCVars.ReducedMotion);
    }

    protected sealed override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (PixelSize.X <= 0 || PixelSize.Y <= 0)
            return;

        _sprites?.Render(handle);
        DrawDevice(new PixelCanvas(handle, UIScale));
    }

    protected sealed override bool HasPoint(Vector2 point)
    {
        // The engine asks about every point of the screen, not only about those inside the window.
        var art = ToArt(point);
        return art.X >= 0 && art.Y >= 0 && art.X < ArtSize.X && art.Y < ArtSize.Y && IsOnDevice(art);
    }

    protected sealed override DragMode GetDragModeFor(Vector2 relativeMousePos)
    {
        return DragMode.Move;
    }

    protected sealed override Vector2 MeasureOverride(Vector2 availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(availableSize);
        }

        return PixelLayout.Box(UIScale, UIBox2i.FromDimensions(Vector2i.Zero, ArtSize)).Size;
    }

    protected sealed override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        foreach (var (part, art) in _parts)
        {
            Place(part, art);
        }

        ArrangeParts();
        return finalSize;
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        // Covers both the player closing the window and the server closing the interface.
        _sprites?.Release();
        _painter?.Release();
    }
}
