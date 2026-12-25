using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Replay.UI;

/// <summary>
/// List row with an entity sprite, two lines of text and buttons to follow the entity or look through its eyes.
/// </summary>
public sealed class ReplayEntityRow : PanelContainer
{
    private static readonly Color Background = Color.FromHex("#25262F");
    private static readonly Color HighlightBackground = Color.FromHex("#2F3A4F");

    private readonly ReplayViewerSystem _viewer;
    private readonly StyleBoxFlat _style = new() { BackgroundColor = Background };
    private readonly SpriteView _sprite;
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly Button _follow;
    private readonly Button _pov;

    public EntityUid? Entity { get; private set; }

    public ReplayEntityRow(ReplayViewerSystem viewer)
    {
        _viewer = viewer;
        PanelOverride = _style;
        HorizontalExpand = true;

        _sprite = new SpriteView
        {
            SetSize = new Vector2(32, 32),
            OverrideDirection = Direction.South,
            VerticalAlignment = VAlignment.Center,
        };

        _title = new Label { ClipText = true };
        _subtitle = new Label { ClipText = true, StyleClasses = { "LabelSubText" } };

        _follow = new Button
        {
            Text = Loc.GetString("replay-viewer-follow"),
            ToolTip = Loc.GetString("replay-viewer-follow-tooltip"),
            StyleClasses = { "OpenRight" },
            VerticalAlignment = VAlignment.Center,
        };

        _pov = new Button
        {
            Text = Loc.GetString("replay-viewer-pov"),
            ToolTip = Loc.GetString("replay-viewer-pov-tooltip"),
            StyleClasses = { "OpenLeft" },
            VerticalAlignment = VAlignment.Center,
        };

        _follow.OnPressed += _ =>
        {
            if (Entity is { } entity)
                _viewer.Follow(entity);
        };

        _pov.OnPressed += _ =>
        {
            if (Entity is { } entity)
                _viewer.Spectate(entity);
        };

        var text = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
            Children = { _title, _subtitle },
        };

        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            Margin = new Thickness(4, 2),
            SeparationOverride = 6,
            Children = { _sprite, text, _follow, _pov },
        });
    }

    public void Update(EntityUid? entity, string title, Color titleColor, string subtitle, bool highlight = false)
    {
        if (Entity != entity)
        {
            Entity = entity;
            _sprite.SetEntity(entity);
        }

        if (_title.Text != title)
            _title.Text = title;

        if (_subtitle.Text != subtitle)
            _subtitle.Text = subtitle;

        _title.FontColorOverride = titleColor;
        _follow.Disabled = entity == null;
        _pov.Disabled = entity == null;

        var canPov = entity is not { } uid || _viewer.CanSpectate(uid);
        if (_pov.Visible != canPov)
        {
            _pov.Visible = canPov;
            if (canPov)
                _follow.AddStyleClass("OpenRight");
            else
                _follow.RemoveStyleClass("OpenRight");
        }
        _style.BackgroundColor = highlight ? HighlightBackground : Background;
    }
}
