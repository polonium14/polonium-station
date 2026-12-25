using Content.Shared._Polonium.Research;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Goobstation.Research.UI;

/// <summary>
/// A technology in the research tree, colored by its status.
/// Ported from Goob-Station: https://github.com/Goob-Station/Goob-Station/pull/7486
/// </summary>
public sealed class ResearchTreeButton : ContainerButton
{
    public static readonly Color SelectedBorderColor = Color.White;

    private readonly StyleBoxFlat _box = new() { BorderThickness = new Thickness(2) };

    public readonly TextureRect Icon;

    /// <summary>
    /// Shown in place of the icon of a technology that is not revealed.
    /// </summary>
    public readonly Label UnknownLabel;

    public ResearchTreeStatus State
    {
        get => _state;
        set
        {
            _state = value;
            UpdateColors();
        }
    }

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            UpdateColors();
        }
    }

    private ResearchTreeStatus _state = ResearchTreeStatus.Unknown;
    private bool _selected;

    public ResearchTreeButton()
    {
        StyleBoxOverride = _box;
        Icon = new TextureRect
        {
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            CanShrink = true,
            Margin = new Thickness(2),
        };
        AddChild(Icon);

        UnknownLabel = new Label
        {
            Text = "?",
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
        };
        AddChild(UnknownLabel);
        UpdateColors();
    }

    public static (Color Background, Color Hovered, Color Border) GetColors(ResearchTreeStatus state)
    {
        return state switch
        {
            ResearchTreeStatus.Researched => (Color.DarkOliveGreen, Color.PaleGreen, Color.LimeGreen),
            ResearchTreeStatus.Available => (Color.FromHex("#7c7d2a"), Color.FromHex("#ecfa52"), Color.FromHex("#e8fa25")),
            ResearchTreeStatus.TooExpensive => (Color.FromHex("#6b572f"), Color.FromHex("#fad398"), Color.FromHex("#cca031")),
            ResearchTreeStatus.Unknown => (Color.FromHex("#2b2b31"), Color.FromHex("#4a4a54"), Color.FromHex("#6b6b75")),
            _ => (Color.DarkRed, Color.PaleVioletRed, Color.Crimson),
        };
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        UpdateColors();
    }

    private void UpdateColors()
    {
        var (background, hovered, border) = GetColors(_state);
        _box.BackgroundColor = DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed ? hovered : background;
        _box.BorderColor = _selected ? SelectedBorderColor : border;
    }
}
