using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Polonium.Replay.UI;

/// <summary>
/// Replay time bar with bookmark marks; click or drag to jump in time.
/// </summary>
public sealed class ReplayTimeline : Control
{
    private static readonly Color TrackColor = Color.FromHex("#3B3E4E");
    private static readonly Color PlayedColor = Color.FromHex("#4F86C6");
    private static readonly Color BookmarkColor = Color.FromHex("#E8C547");
    private static readonly Color CursorColor = Color.FromHex("#FFFFFF");
    private static readonly Color HoverColor = Color.FromHex("#FFFFFF66");
    private static readonly Color LabelBackground = Color.FromHex("#111118E6");

    private readonly List<TimeSpan> _bookmarks = new();
    private bool _dragging;
    private float? _hoverRatio;

    public TimeSpan Duration { get; set; }
    public TimeSpan Current { get; set; }

    public event Action<TimeSpan>? OnSeek;

    public ReplayTimeline()
    {
        MouseFilter = MouseFilterMode.Stop;
        MinHeight = 24;
    }

    public void SetBookmarks(IEnumerable<TimeSpan> bookmarks)
    {
        _bookmarks.Clear();
        _bookmarks.AddRange(bookmarks);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _dragging = true;
        _hoverRatio = RatioAt(args.RelativePosition.X);
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick || !_dragging)
            return;

        _dragging = false;
        OnSeek?.Invoke(Duration * RatioAt(args.RelativePosition.X));
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        _hoverRatio = RatioAt(args.RelativePosition.X);
    }

    protected override void MouseExited()
    {
        base.MouseExited();

        if (!_dragging)
            _hoverRatio = null;
    }

    private float RatioAt(float x)
    {
        return Size.X <= 0 ? 0f : Math.Clamp(x / Size.X, 0f, 1f);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var size = PixelSize;
        if (size.X <= 0 || size.Y <= 0)
            return;

        var scale = UIScale;
        var middle = size.Y / 2f;
        var halfTrack = 3f * scale;
        var ratio = Duration > TimeSpan.Zero ? (float) Math.Clamp(Current / Duration, 0, 1) : 0f;

        handle.DrawRect(new UIBox2(0, middle - halfTrack, size.X, middle + halfTrack), TrackColor);
        handle.DrawRect(new UIBox2(0, middle - halfTrack, size.X * ratio, middle + halfTrack), PlayedColor);

        if (Duration > TimeSpan.Zero)
        {
            foreach (var bookmark in _bookmarks)
            {
                var x = size.X * (float) Math.Clamp(bookmark / Duration, 0, 1);
                handle.DrawRect(new UIBox2(x - scale, middle - 7f * scale, x + scale, middle + 7f * scale), BookmarkColor);
            }
        }

        var cursor = size.X * ratio;
        handle.DrawRect(new UIBox2(cursor - 2f * scale, middle - 8f * scale, cursor + 2f * scale, middle + 8f * scale), CursorColor);

        if (_hoverRatio is not { } hover)
            return;

        var hoverX = size.X * hover;
        handle.DrawRect(new UIBox2(hoverX - scale / 2f, 0, hoverX + scale / 2f, size.Y), HoverColor);

        var font = UserInterfaceManager.ThemeDefaults.DefaultFont;
        var text = ReplayTimeFormat.Format(Duration * hover);
        var textSize = handle.GetDimensions(font, text, scale);
        var padding = 3f * scale;
        var left = Math.Clamp(hoverX - textSize.X / 2f, padding, Math.Max(padding, size.X - textSize.X - padding));
        var top = middle - textSize.Y / 2f;

        handle.DrawRect(new UIBox2(left - padding, top - 1, left + textSize.X + padding, top + textSize.Y + 1), LabelBackground);
        handle.DrawString(font, new Vector2(left, top), text, scale, Color.White);
    }
}

public static class ReplayTimeFormat
{
    public static string Format(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
            time = TimeSpan.Zero;

        return $"{(int) time.TotalHours}:{time.Minutes:D2}:{time.Seconds:D2}";
    }

    public static bool TryParse(string text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        var parts = text.Trim().Split(':');
        if (parts.Length is 0 or > 3)
            return false;

        var seconds = 0;
        foreach (var part in parts)
        {
            if (!int.TryParse(part, out var value) || value < 0)
                return false;

            seconds = seconds * 60 + value;
        }

        time = TimeSpan.FromSeconds(seconds);
        return true;
    }
}
