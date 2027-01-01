using System.Numerics;
using Content.Client._Polonium.Photography;
using Content.Shared._Polonium.Forensics;
using Content.Shared._Polonium.Photography;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Utility;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Polonium.Forensics;

/// <summary>
/// One photo or paper pinned to the detective's board.
/// </summary>
public sealed partial class DetectiveBoardCard : PanelContainer
{
    [Dependency] private IClyde _clyde = default!;

    public static readonly Vector2 CardSize = new(210, 230);

    private static readonly Color PaperColor = Color.FromHex("#f3efe4");
    private static readonly Color InkColor = Color.FromHex("#1a1a1a");
    private static readonly Color PinColor = Color.FromHex("#c01818");
    private static readonly Color ActivePinColor = Color.FromHex("#ffd23c");

    private const int Padding = 6;
    private const int PinSize = 20;
    private const int ExcerptLength = 160;

    public event Action<Vector2>? OnDragged;
    public event Action? OnDropped;
    public event Action? OnPinPressed;
    public event Action? OnLook;
    public event Action? OnDescribe;
    public event Action? OnUnpin;

    private readonly Button _pin;
    private readonly Label _name;
    private readonly RichTextLabel _description;
    private readonly RichTextLabel _excerpt;
    private readonly TextureRect _image;
    private OwnedTexture? _texture;

    public bool Dragging { get; private set; }

    /// <summary>
    /// Where the strings are tied, on the board.
    /// </summary>
    public Vector2 PinPosition => Position + new Vector2(Padding + PinSize / 2f, Padding + PinSize / 2f);

    public DetectiveBoardCard()
    {
        IoCManager.InjectDependencies(this);

        MouseFilter = MouseFilterMode.Stop;
        MinSize = CardSize;
        MaxWidth = CardSize.X;
        PanelOverride = new StyleBoxFlat
        {
            BackgroundColor = PaperColor,
            BorderColor = InkColor,
            BorderThickness = new Thickness(1),
            ContentMarginLeftOverride = Padding,
            ContentMarginRightOverride = Padding,
            ContentMarginTopOverride = Padding,
            ContentMarginBottomOverride = Padding,
        };

        _pin = new Button
        {
            MinSize = new Vector2(PinSize, PinSize),
            ToolTip = Loc.GetString("detective-board-pin-tooltip"),
            ModulateSelfOverride = PinColor,
        };
        _pin.OnPressed += _ => OnPinPressed?.Invoke();
        _name = new Label
        {
            FontColorOverride = InkColor,
            ClipText = true,
            HorizontalExpand = true,
            Margin = new Thickness(6, 0, 0, 0),
        };
        _image = new TextureRect
        {
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            MinSize = new Vector2(PhotographyConstants.PhotoSizePixels, PhotographyConstants.PhotoSizePixels),
            Visible = false,
        };
        _excerpt = new RichTextLabel { VerticalExpand = true, VerticalAlignment = VAlignment.Top };
        _description = new RichTextLabel();

        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children =
            {
                new BoxContainer { Children = { _pin, _name } },
                _image,
                _excerpt,
                _description,
                new BoxContainer
                {
                    Children =
                    {
                        CreateButton("detective-board-look", () => OnLook?.Invoke()),
                        CreateButton("detective-board-edit", () => OnDescribe?.Invoke()),
                        CreateButton("detective-board-unpin", () => OnUnpin?.Invoke()),
                    },
                },
            },
        });
    }

    private static Button CreateButton(LocId text, Action pressed)
    {
        var button = new Button { Text = Loc.GetString(text), HorizontalExpand = true };
        button.OnPressed += _ => pressed();
        return button;
    }

    public void UpdateEvidence(DetectiveEvidence evidence)
    {
        _name.Text = evidence.Name;
        _image.Visible = evidence.IsPhoto;
        _excerpt.Visible = !evidence.IsPhoto;
        _description.Visible = evidence.Description.Length > 0;
        _description.SetMessage(evidence.Description, InkColor);
    }

    public void UpdateContent(DetectiveBoardContentMessage content)
    {
        if (content.Text != null)
        {
            var text = FormattedMessage.RemoveMarkupPermissive(content.Text);
            _excerpt.SetMessage(text.Length > ExcerptLength ? text[..ExcerptLength] + "…" : text, InkColor);
        }

        if (content.Photo is not { Length: PhotographyConstants.PhotoByteLength } photo)
            return;

        _texture?.Dispose();
        var size = new Vector2i(PhotographyConstants.PhotoSizePixels, PhotographyConstants.PhotoSizePixels);
        _texture = _clyde.CreateBlankTexture<Rgba32>(size);
        _texture.SetSubImage(Vector2i.Zero, size, PhotoCodec.ToPixels(photo));
        _image.Texture = _texture;
    }

    public void HighlightPin(bool active)
    {
        _pin.ModulateSelfOverride = active ? ActivePinColor : PinColor;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        Dragging = true;
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick || !Dragging)
            return;

        Dragging = false;
        OnDropped?.Invoke();
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        if (Dragging)
            OnDragged?.Invoke(args.Relative);
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        _image.Texture = null;
        _texture?.Dispose();
        _texture = null;
    }
}
