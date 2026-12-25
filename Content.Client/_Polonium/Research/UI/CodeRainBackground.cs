using System.Numerics;
using System.Text;
using Content.Client.Resources;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.Research.UI;

/// <summary>
/// Columns of dim green characters falling behind other controls. They stand still if the player prefers reduced motion.
/// </summary>
public sealed partial class CodeRainBackground : Control
{
    private const string Characters = "0123456789ABCDEFGHJKLMNPRSTUVWXYZ<>[]{}()=+-*/%&|!?;:#$";
    private const int FontSize = 10;
    private const int MinTrail = 6;
    private const int MaxTrail = 18;

    // In rows per second.
    private const float MinSpeed = 3f;
    private const float MaxSpeed = 9f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IResourceCache _cache = default!;
    [Dependency] private IRobustRandom _random = default!;

    /// <summary>
    /// Kept dim, so that the tree in front stays readable.
    /// </summary>
    public Color TrailColor { get; set; } = Color.FromHex("#00c040").WithAlpha(0.2f);
    public Color HeadColor { get; set; } = Color.FromHex("#a0ffb8").WithAlpha(0.3f);

    private readonly Font _font;
    private readonly List<Column> _columns = new();
    private Vector2 _cell;
    private int _rows;

    public CodeRainBackground()
    {
        IoCManager.InjectDependencies(this);
        _font = _cache.GetFont(ResearchTreeConsoleMenu.CodeFont, FontSize);
        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
    }

    protected override void Resized()
    {
        base.Resized();
        UpdateGrid();
    }

    protected override void UIScaleChanged()
    {
        base.UIScaleChanged();
        UpdateGrid();
    }

    private void UpdateGrid()
    {
        var height = _font.GetLineHeight(UIScale);
        var width = _font.GetCharMetrics(new Rune('0'), UIScale)?.Advance ?? height;
        if (width <= 0 || height <= 0 || PixelSize.X <= 0 || PixelSize.Y <= 0)
        {
            _columns.Clear();
            _rows = 0;
            return;
        }

        _cell = new Vector2(width * 1.5f, height);
        _rows = (int) MathF.Ceiling(PixelSize.Y / _cell.Y);

        var count = (int) MathF.Ceiling(PixelSize.X / _cell.X);
        if (_columns.Count > count)
            _columns.RemoveRange(count, _columns.Count - count);

        while (_columns.Count < count)
        {
            // Start anywhere, so that the background is not empty at first.
            _columns.Add(NewColumn(_random.NextFloat(0, _rows + MaxTrail)));
        }
    }

    private Column NewColumn(float head)
    {
        return new Column(head, _random.NextFloat(MinSpeed, MaxSpeed), _random.Next(MinTrail, MaxTrail + 1), _random.Next());
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_cfg.GetCVar(CCVars.ReducedMotion))
            return;

        for (var i = 0; i < _columns.Count; i++)
        {
            var column = _columns[i];
            var head = column.Head + column.Speed * args.DeltaSeconds;
            _columns[i] = head - column.Trail > _rows ? NewColumn(0) : column with { Head = head };
        }
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var ascent = _font.GetAscent(UIScale);
        for (var i = 0; i < _columns.Count; i++)
        {
            var column = _columns[i];
            var head = (int) column.Head;
            for (var j = 0; j < column.Trail; j++)
            {
                var row = head - j;
                if (row < 0 || row >= _rows)
                    continue;

                // A character belongs to its cell, so characters do not change while the column falls past them.
                var character = Characters[(int) ((uint) HashCode.Combine(column.Seed, row) % Characters.Length)];
                var color = j == 0 ? HeadColor : TrailColor.WithAlpha(TrailColor.A * (1f - (float) j / column.Trail));
                _font.DrawChar(handle, new Rune(character), new Vector2(i * _cell.X, row * _cell.Y + ascent), UIScale, color);
            }
        }
    }

    private readonly record struct Column(float Head, float Speed, int Trail, int Seed);
}
