using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Goobstation.Research.UI;

/// <summary>
/// A view of nodes on a grid with lines between them, which can be dragged and zoomed.
/// Ported from Goob-Station: https://github.com/Goob-Station/Goob-Station/pull/7486
/// </summary>
public sealed class NodeTreeView : Control
{
    public float Spacing { get; set; } = 96f;
    public Vector2 NodeSize { get; set; } = new(64, 64);
    public float MinZoom { get; set; } = 0.375f;
    public float MaxZoom { get; set; } = 2f;
    public float ZoomStep { get; set; } = 0.125f;
    public float EdgeThickness { get; set; } = 2f;
    public Color EdgeColor { get; set; } = Color.FromHex("#6b6b75");
    public Color HighlightColor { get; set; } = Color.White;

    private readonly Dictionary<Control, Placement> _placements = new();
    private readonly List<NodeTreeEdge> _edges = new();
    private Vector2 _pan;
    private float _zoom = 1f;
    private bool _dragging;
    private bool _fitQueued;

    public NodeTreeView()
    {
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
    }

    public void AddNode(Control node, Vector2 position)
    {
        _placements[node] = new Placement(position, true);
        AddChild(node);
    }

    public void AddDecoration(Control control, Vector2 position)
    {
        _placements[control] = new Placement(position, false);
        AddChild(control);
    }

    public NodeTreeEdge AddEdge(Control from, Control to)
    {
        var edge = new NodeTreeEdge(from, to);
        _edges.Add(edge);
        return edge;
    }

    public void Clear()
    {
        _edges.Clear();
        _placements.Clear();
        RemoveAllChildren();
    }

    /// <summary>
    /// Shows the whole tree, or as much of it as the smallest zoom allows.
    /// </summary>
    public void Recenter()
    {
        _fitQueued = true;
        InvalidateArrange();
    }

    private void Fit(Vector2 availableSize)
    {
        if (_placements.Count == 0)
            return;

        var min = new Vector2(float.MaxValue);
        var max = new Vector2(float.MinValue);
        foreach (var placement in _placements.Values)
        {
            min = Vector2.Min(min, placement.Position);
            max = Vector2.Max(max, placement.Position);
        }

        // Positions are centers, so half a cell is needed on every side.
        var size = (max - min + Vector2.One) * Spacing;
        _zoom = Math.Clamp(MathF.Min(availableSize.X / size.X, availableSize.Y / size.Y), MinZoom, 1f);
        _pan = -(min + max) / 2 * Spacing * _zoom;
    }

    protected override void ChildRemoved(Control child)
    {
        base.ChildRemoved(child);

        _placements.Remove(child);
        _edges.RemoveAll(e => e.From == child || e.To == child);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var nodeSize = NodeSize * _zoom;
        foreach (var child in Children)
        {
            var scaled = _placements.TryGetValue(child, out var placement) && placement.Scaled;
            child.Measure(scaled ? nodeSize : new Vector2(float.PositiveInfinity, float.PositiveInfinity));
        }

        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        // The real size is only known here, so nodes have to be measured again for the new zoom.
        if (_fitQueued)
        {
            _fitQueued = false;
            Fit(finalSize);
            MeasureOverride(finalSize);
        }

        var origin = finalSize / 2 + _pan;
        var nodeSize = NodeSize * _zoom;
        foreach (var child in Children)
        {
            if (!_placements.TryGetValue(child, out var placement))
            {
                child.Arrange(UIBox2.FromDimensions(Vector2.Zero, child.DesiredSize));
                continue;
            }

            var size = placement.Scaled ? nodeSize : child.DesiredSize;
            var center = origin + placement.Position * Spacing * _zoom;
            child.Arrange(UIBox2.FromDimensions(center - size / 2, size));
        }

        return finalSize;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var thickness = MathF.Max(1f, EdgeThickness * UIScale * _zoom);
        var spacing = Spacing * UIScale * _zoom;

        // Highlighted lines go last, so that others do not cover them.
        foreach (var highlighted in new[] { false, true })
        {
            foreach (var edge in _edges)
            {
                if (edge.Highlighted != highlighted)
                    continue;

                DrawEdge(handle, PixelCenter(edge.From), PixelCenter(edge.To), spacing, thickness, highlighted ? HighlightColor : EdgeColor);
            }
        }
    }

    private static Vector2 PixelCenter(Control control)
    {
        return (Vector2) control.PixelPosition + (Vector2) control.PixelSize / 2;
    }

    /// <summary>
    /// Draws a line down to a lower node. Lines that pass other rows go through the gap between columns, not behind the nodes there.
    /// </summary>
    private static void DrawEdge(DrawingHandleScreen handle, Vector2 from, Vector2 to, float spacing, float thickness, Color color)
    {
        var top = from.Y + spacing / 2;
        var bottom = to.Y - spacing / 2;
        var isNextRow = bottom - top < spacing / 2;
        var lane = isNextRow ? to.X : to.X + (from.X < to.X ? -spacing / 2 : spacing / 2);

        DrawSegment(handle, from, new Vector2(from.X, top), thickness, color);
        DrawSegment(handle, new Vector2(from.X, top), new Vector2(lane, top), thickness, color);
        DrawSegment(handle, new Vector2(lane, top), new Vector2(lane, bottom), thickness, color);
        DrawSegment(handle, new Vector2(lane, bottom), new Vector2(to.X, bottom), thickness, color);
        DrawSegment(handle, new Vector2(to.X, bottom), to, thickness, color);
    }

    private static void DrawSegment(DrawingHandleScreen handle, Vector2 a, Vector2 b, float thickness, Color color)
    {
        // Thin lines between two pixels would not be drawn at all, so keep to whole pixels.
        var width = new Vector2(MathF.Round(thickness));
        var topLeft = Vector2Helpers.Floored(Vector2.Min(a, b) - width / 2);
        var bottomRight = Vector2Helpers.Floored(Vector2.Max(a, b) - width / 2);
        handle.DrawRect(new UIBox2(topLeft, bottomRight + width), color);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _dragging = true;
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function == EngineKeyFunctions.UIClick)
            _dragging = false;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        if (!_dragging)
            return;

        _pan += args.Relative;
        InvalidateArrange();
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);

        var zoom = Math.Clamp(_zoom + MathF.Sign(args.Delta.Y) * ZoomStep, MinZoom, MaxZoom);
        args.Handle();

        if (MathHelper.CloseTo(zoom, _zoom))
            return;

        var cursor = args.RelativePosition - Size / 2;
        _pan = cursor - (cursor - _pan) * (zoom / _zoom);
        _zoom = zoom;
        InvalidateMeasure();
        InvalidateArrange();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        _dragging = false;
    }

    private readonly record struct Placement(Vector2 Position, bool Scaled);
}

public sealed class NodeTreeEdge(Control from, Control to)
{
    public readonly Control From = from;
    public readonly Control To = to;
    public bool Highlighted;
}
