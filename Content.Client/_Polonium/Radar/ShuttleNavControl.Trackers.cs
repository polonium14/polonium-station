using System.Numerics;
using Content.Shared._Polonium.Radar;
using Robust.Client.Graphics;
using Robust.Shared.Map;

namespace Content.Client.Shuttles.UI;

public sealed partial class ShuttleNavControl
{
    private const float TrackerDotRadius = 3f;
    private const float TrackerRingRadius = 7f;

    // The window header and borders hide the outermost part of the view.
    private const float TrackerEdgeMargin = 24f;

    private static readonly Color TrackerColor = Color.FromHex("#FF6B5E");

    private readonly List<UIBox2> _trackerLabels = new();
    private List<RadarTrackerData> _trackers = new();

    public void UpdateTrackers(List<RadarTrackerData> trackers)
    {
        _trackers = trackers;
    }

    private void DrawTrackers(DrawingHandleScreen handle, MapCoordinates radar, Matrix3x2 worldToView)
    {
        _trackerLabels.Clear();

        foreach (var tracker in _trackers)
        {
            var coordinates = EntManager.GetCoordinates(tracker.Coordinates);
            if (!coordinates.IsValid(EntManager))
                continue;

            var position = _transform.ToMapCoordinates(coordinates);
            if (position.MapId != radar.MapId)
                continue;

            var ringRadius = TrackerRingRadius * UIScale;
            var marker = ClampToView(Vector2.Transform(position.Position, worldToView));
            handle.DrawCircle(marker, TrackerDotRadius * UIScale, Color.ToSrgb(TrackerColor));
            handle.DrawCircle(marker, ringRadius, Color.ToSrgb(TrackerColor), false);

            var distance = (position.Position - radar.Position).Length();
            var text = Loc.GetString("shuttle-console-iff-label",
                ("name", tracker.Label ?? Loc.GetString("radar-tracker-default-label")),
                ("distance", $"{distance:0.0}"));

            handle.DrawString(Font, PlaceTrackerLabel(handle.GetDimensions(Font, text, 1f), marker, ringRadius), text, TrackerColor);
        }
    }

    /// <summary>
    /// Pulls a point outside the view to its edge without changing its direction from the center.
    /// </summary>
    private Vector2 ClampToView(Vector2 point)
    {
        var offset = point - MidPointVector;
        var excess = MathF.Max(MathF.Abs(offset.X), MathF.Abs(offset.Y)) / (MidPoint - TrackerEdgeMargin * UIScale);

        return excess > 1f ? MidPointVector + offset / excess : point;
    }

    /// <summary>
    /// Finds a spot over the marker for its label, past the labels of the trackers next to it.
    /// Grid labels are always under their grids, so this keeps the two apart.
    /// </summary>
    private Vector2 PlaceTrackerLabel(Vector2 size, Vector2 marker, float markerRadius)
    {
        var margin = TrackerEdgeMargin * UIScale;
        var above = marker.Y - markerRadius - size.Y >= margin;
        var x = Math.Max(0f, Math.Min(marker.X - size.X / 2f, PixelSize.X - size.X));
        var y = above ? marker.Y - markerRadius - size.Y : marker.Y + markerRadius;
        var box = UIBox2.FromDimensions(new Vector2(x, y), size);

        for (var i = 0; i < _trackerLabels.Count; i++)
        {
            var other = _trackerLabels[i];
            if (!other.Intersects(box))
                continue;

            y = above ? other.Top - size.Y - 1f : other.Bottom + 1f;
            box = UIBox2.FromDimensions(new Vector2(x, y), size);
            i = -1;
        }

        _trackerLabels.Add(box);
        return box.TopLeft;
    }
}
