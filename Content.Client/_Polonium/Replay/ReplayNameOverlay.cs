using System.Numerics;
using Content.Client.Stylesheets.Fonts;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;

namespace Content.Client._Polonium.Replay;

/// <summary>
/// Draws character names above players while watching a replay.
/// </summary>
public sealed class ReplayNameOverlay : Overlay
{
    private readonly ReplayViewerSystem _viewer;
    private readonly IEyeManager _eye;
    private readonly IUserInterfaceManager _ui;
    private readonly Font _font;
    private readonly Font _detailFont;
    private readonly List<ReplayNameLabel> _labels = new();

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    public ReplayNameOverlay(ReplayViewerSystem viewer, IEyeManager eye, IUserInterfaceManager ui, IResourceCache resourceCache)
    {
        _viewer = viewer;
        _eye = eye;
        _ui = ui;
        ZIndex = 190;

        var fonts = new NotoFontFamilyStack(resourceCache);
        _font = fonts.GetFont(10, FontKind.Bold);
        _detailFont = fonts.GetFont(8);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        _viewer.GetNameLabels(args.MapId, args.WorldAABB, _labels);
        if (_labels.Count == 0)
            return;

        var handle = args.ScreenHandle;
        var scale = _ui.RootControl.UIScale;
        var outline = TextOutline.Default;
        var lift = new Vector2(0f, 26f * scale);

        foreach (var label in _labels)
        {
            var anchor = _eye.WorldToScreen(label.Position) - lift;
            var alpha = label.Dimmed ? 0.6f : 1f;

            var nameSize = handle.GetDimensions(_font, label.Name, scale);
            var namePos = anchor - new Vector2(nameSize.X / 2f, nameSize.Y);
            handle.DrawString(_font, namePos.Rounded(), label.Name, scale, label.Color.WithAlpha(alpha), outline);

            if (label.Detail is not { } detail)
                continue;

            var detailSize = handle.GetDimensions(_detailFont, detail, scale);
            var detailPos = anchor - new Vector2(detailSize.X / 2f, 0f);
            handle.DrawString(_detailFont, detailPos.Rounded(), detail, scale, Color.LightGray.WithAlpha(alpha), outline);
        }

        _labels.Clear();
    }
}

public readonly record struct ReplayNameLabel(Vector2 Position, string Name, string? Detail, Color Color, bool Dimmed);
