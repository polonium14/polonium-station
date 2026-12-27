using System.Numerics;
using Content.Shared._Polonium.Meme;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Polonium.Meme;

/// <summary>
/// Where the people the anomaly has taken root in are, seen from its host. Up is up on the screen of the player.
/// </summary>
public sealed partial class MemeRadar : Control
{
    private const int Rings = 3;
    private const float LeastRange = 15f;
    private const float MostRange = 80f;
    private const float LineHeight = 12f;
    private const float Dot = 5f;
    private const float Reach = 10f;

    private static readonly Color Screen = Color.FromHex("#0b1215");
    private static readonly Color Grid = Color.FromHex("#1f807b");
    private static readonly Color OutOfReach = Color.FromHex("#8a9a9c");

    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IResourceCache _resources = default!;

    private readonly Font _font;
    private readonly List<MemePerson> _people = new List<MemePerson>();
    private readonly List<UIBox2> _names = new List<UIBox2>();

    public NetEntity? Chosen;

    public event Action<NetEntity>? OnPick;

    public MemeRadar()
    {
        IoCManager.InjectDependencies(this);
        _font = new VectorFont(_resources.GetResource<FontResource>("/Fonts/NotoSans/NotoSans-Regular.ttf"), 9);
        MouseFilter = MouseFilterMode.Stop;
    }

    public void SetPeople(IEnumerable<MemePerson> people)
    {
        _people.Clear();
        _people.AddRange(people);
    }

    private float Range()
    {
        var range = LeastRange;
        foreach (var person in _people)
        {
            if (person.Offset is { } offset)
                range = MathF.Max(range, offset.Length());
        }

        return MathF.Min(range, MostRange);
    }

    private Vector2 Middle => new Vector2(PixelSize.X, PixelSize.Y) / 2f;

    private float Radius => MathF.Min(PixelSize.X, PixelSize.Y) / 2f - Dot * 2f * UIScale;

    private Vector2 Place(Vector2 offset, float range)
    {
        var turned = _eye.CurrentEye.Rotation.RotateVec(offset);
        var length = turned.Length();
        if (length <= 0f)
            return Middle;

        // The square root keeps those near from being crammed into the middle by one who is far.
        // Someone farther than the radar reaches stays on its rim.
        var share = MathF.Sqrt(MathF.Min(length / range, 1f));
        return Middle + new Vector2(turned.X, -turned.Y) / length * share * Radius;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var middle = Middle;
        var radius = Radius;
        var range = Range();

        handle.DrawCircle(middle, radius, Screen);
        for (var i = 1; i <= Rings; i++)
        {
            var ring = radius * i / Rings;
            handle.DrawCircle(middle, ring, Grid, false);
            var label = Loc.GetString("meme-people-window-ring", ("distance", (int) MathF.Round(range * i * i / (Rings * Rings))));
            handle.DrawString(_font, middle + new Vector2(3f * UIScale, -ring), label, UIScale, Grid);
        }

        handle.DrawLine(middle - new Vector2(radius, 0f), middle + new Vector2(radius, 0f), Grid.WithAlpha(0.5f));
        handle.DrawLine(middle - new Vector2(0f, radius), middle + new Vector2(0f, radius), Grid.WithAlpha(0.5f));

        handle.DrawCircle(middle, Dot * UIScale, Color.White);

        _names.Clear();
        foreach (var person in _people)
        {
            if (person.Offset is not { } offset)
                continue;

            var place = Place(offset, range);
            var color = CanBeJumpedTo(person) ? MemeSystem.Turquoise : OutOfReach;
            handle.DrawCircle(place, Dot * UIScale, color);
            if (person.Entity == Chosen)
                handle.DrawCircle(place, (Dot + 3f) * UIScale, Color.White, false);

            var beside = (Dot + 3f) * UIScale;
            var width = handle.GetDimensions(_font, person.Name, UIScale).X;
            // On the side away from the middle, unless the name doesn't fit there.
            var outer = place.X < middle.X ? -beside - width : beside;
            var left = place.X + outer >= 0f && place.X + outer + width <= PixelSize.X
                ? outer
                : place.X < middle.X ? beside : -beside - width;
            var name = Free(place + new Vector2(left, -(Dot + 3f) * UIScale), width);
            handle.DrawString(_font, name, person.Name, UIScale, color);
        }
    }

    /// <summary>
    /// Names of people close to each other go one under another.
    /// </summary>
    private Vector2 Free(Vector2 corner, float width)
    {
        var size = new Vector2(width, LineHeight * UIScale);
        var box = UIBox2.FromDimensions(corner, size);
        for (var i = 0; i < _names.Count; i++)
        {
            if (!_names[i].Intersects(box))
                continue;

            // Touching counts as intersecting, hence the gap.
            box = UIBox2.FromDimensions(new Vector2(box.Left, _names[i].Bottom + 1f), size);
            i = -1;
        }

        _names.Add(box);
        return box.TopLeft;
    }

    public static bool CanBeJumpedTo(MemePerson person)
    {
        return person.State is not (MemePersonState.Dead or MemePersonState.Bodiless or MemePersonState.Shielded or MemePersonState.Medicated);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        var range = Range();
        var near = new List<NetEntity>();
        foreach (var person in _people)
        {
            if (person.Offset is { } offset && (Place(offset, range) - args.RelativePixelPosition).Length() <= Reach * UIScale)
                near.Add(person.Entity);
        }

        if (near.Count == 0)
            return;

        // Clicking a pile of dots again goes on to the next of them.
        var next = Chosen is { } chosen ? (near.IndexOf(chosen) + 1) % near.Count : 0;
        OnPick?.Invoke(near[next]);
        args.Handle();
    }
}
