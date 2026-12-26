using System.Numerics;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Polonium.Horror;

/// <summary>
/// Paints an eldritch horror pixel by pixel: a lump of flesh with a maw full of teeth, scattered eyes and curling tentacles.
/// Everything sticks to the pixel grid of the ground, so tentacles that hold on don't shimmer while the body moves.
/// </summary>
public sealed class HorrorPainter
{
    public const int Size = 112;

    private const int PixelsPerTile = 32;
    private const float Center = Size / 2f;

    private const float BodyRadius = 7.6f;
    private const float Flatness = 0.8f;
    private const float Lumps = 0.5f;
    private const float RootWidth = 4.2f;
    private const float TipWidth = 1.14f;
    private const float Curl = 0.25f;
    private const float StepHeight = 5f;
    private const int MawWidth = 4;
    private const float MawHeight = 0.375f;

    private static readonly float[] Suckers = [0.3f, 0.64f, 0.98f];

    private static readonly (Vector2 Place, bool Big)[] Eyes =
    [
        (new Vector2(-0.55f, 0.72f), false),
        (new Vector2(0.98f, 0.3f), false),
        (new Vector2(-0.2f, -0.95f), false),
        (new Vector2(-0.95f, -0.12f), true),
        (new Vector2(0.42f, 0.78f), true),
    ];

    private static readonly Color Ink = new(15, 11, 18);
    private static readonly Color Bone = new(245, 239, 245);
    private static readonly Rgba32 Tooth = ToPixel(Bone);
    private static readonly Rgba32 ToothShade = Mix(Bone, Ink, 0.2f);
    private static readonly Rgba32 EyeShade = Mix(Bone, Ink, 0.15f);
    private static readonly Rgba32 Pupil = ToPixel(Ink);

    public readonly Rgba32[] Pixels = new Rgba32[Size * Size];

    private readonly Rgba32 _top;
    private readonly Rgba32 _lit;
    private readonly Rgba32 _middle;
    private readonly Rgba32 _tip;
    private readonly Rgba32 _low;
    private readonly Rgba32 _rim;
    private readonly Rgba32 _throat;
    private readonly Rgba32 _sucker;

    private readonly bool[] _mask = new bool[Size * Size];
    private readonly List<int> _covered = new(Size * 4);

    private readonly Limb[] _limbs = new Limb[HorrorRig.TentacleCount];
    private readonly float[] _depth = new float[HorrorRig.TentacleCount];

    private struct Limb
    {
        public Vector2 Root;
        public Vector2 Middle;
        public Vector2 Tip;
        public float Wave;
        public float Phase;
    }

    public Vector2 Offset { get; private set; }

    public HorrorPainter(Color skin, Color gloss, Color suckers)
    {
        _top = ToPixel(gloss);
        _lit = Mix(skin, gloss, 0.55f);
        _middle = ToPixel(skin);
        _tip = Mix(skin, gloss, 0.6f);
        _low = Mix(skin, Ink, 0.32f);
        _rim = Mix(skin, Ink, 0.6f);
        _throat = Mix(skin, Ink, 0.86f);
        _sucker = ToPixel(suckers);
    }

    public void Paint(HorrorRig rig, Vector2 position, float rotation, bool shadow = true)
    {
        Array.Clear(Pixels);

        var (sin, cos) = MathF.SinCos(rotation);
        var ground = ToScreen(position, sin, cos);
        var origin = new Vector2(Round(ground.X), Round(ground.Y));
        Offset = new Vector2(origin.X - ground.X, ground.Y - origin.Y) / PixelsPerTile;

        var time = rig.Time;
        var alive = 1f - rig.Limp;
        var breath = MathF.Sin(time * 2.6f);
        var height = (BodyRadius * 0.55f + 0.5f * breath) * (1f - 0.75f * rig.Limp) + 1f;
        var radius = new Vector2(BodyRadius, BodyRadius * (Flatness - 0.22f * rig.Limp) * (1f + 0.04f * breath));
        var raise = Round(rig.Height * PixelsPerTile);
        var body = ToScreen(position + rig.Lean, sin, cos) - origin + new Vector2(Center, Center - height - raise);
        var core = new Vector2i(Round(body.X), Round(body.Y));

        if (shadow)
            PaintShadow(core + new Vector2i(0, Round(height + 1f) + raise));

        for (var i = 0; i < _limbs.Length; i++)
        {
            ref readonly var tentacle = ref rig.Tentacles[i];
            var tip = ToScreen(tentacle.Tip, sin, cos) - origin;
            var behind = tip.Y - (ground.Y - origin.Y);
            _depth[i] = behind;
            _limbs[i] = Pose(tentacle, i, body, radius, tip + new Vector2(Center, Center - raise), behind < -2.5f && i % 2 == 0 ? rig.Calm * alive * (1f - rig.Low) : 0f, time, alive);
        }

        Array.Sort(_depth, _limbs);
        var front = 0;
        for (; front < _limbs.Length && _depth[front] <= 1.6f; front++)
        {
            PaintLimb(_limbs[front], time);
        }

        PaintBody(core, radius, time * alive, rig.Seed);

        for (; front < _limbs.Length; front++)
        {
            PaintLimb(_limbs[front], time);
        }

        var open = rig.Limp > 0f
            ? 0.8f
            : Math.Clamp(0.32f + 0.3f * breath + 0.45f * (1f - rig.Calm) * MathF.Abs(MathF.Sin(time * 7f)), 0.05f, 1f);
        PaintMaw(new Vector2i(core.X, Round(core.Y - radius.Y * 0.08f)), MathF.Max(1f, radius.Y * MawHeight * (0.45f + 0.55f * open)));

        var gaze = ToScreen(rig.Gaze, sin, cos) / PixelsPerTile;
        for (var i = 0; i < Eyes.Length; i++)
        {
            var wander = MathF.Sin(time * 0.7f + i * 2f) * 0.5f * rig.Calm;
            PaintEye(core + Eyes[i].Place * radius, Eyes[i].Big, gaze + new Vector2(wander, -wander), rig.Limp <= 0f && !Blinks(time, i));
        }
    }

    private static Limb Pose(in HorrorRig.Tentacle tentacle, int index, Vector2 body, Vector2 radius, Vector2 tip, float raised, float time, float alive)
    {
        tip.Y -= tentacle.Lift * StepHeight + raised * (5f + 3f * MathF.Sin(time * 2.1f + index * 1.3f));

        var angle = MathF.Atan2(tip.Y - body.Y, tip.X - body.X);
        var root = body + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius * 0.55f;
        var reach = tip - root;
        var bend = tentacle.Bend * Curl * (1f + 0.25f * MathF.Sin(time * 1.7f + index));
        return new Limb
        {
            Root = root,
            Middle = (root + tip) / 2f + new Vector2(-reach.Y, reach.X) * bend - new Vector2(0f, 1.2f * alive),
            Tip = tip,
            Wave = (1f + raised * 1.6f) * alive,
            Phase = index * 1.9f,
        };
    }

    private void PaintShadow(Vector2i center)
    {
        const float width = BodyRadius * 1.1f;
        for (var y = -2; y <= 2; y++)
        {
            for (var x = (int) -width; x <= width; x++)
            {
                if (x * x / (width * width) + y * y / (2.6f * 2.6f) <= 1f)
                    PutUnder(center + new Vector2i(x, y), 70);
            }
        }
    }

    private void PaintLimb(in Limb limb, float time)
    {
        var length = (limb.Middle - limb.Root).Length() + (limb.Tip - limb.Middle).Length();
        var steps = Math.Max(4, (int) MathF.Ceiling(length * 1.3f));
        var across = new Vector2(limb.Root.Y - limb.Tip.Y, limb.Tip.X - limb.Root.X);
        across /= MathF.Max(1f, across.Length());

        for (var i = 0; i <= steps; i++)
        {
            var progress = i / (float) steps;
            Cover(Along(limb, across, progress, time), MathHelper.Lerp(RootWidth, TipWidth, progress) / 2f);
        }

        foreach (var index in _covered)
        {
            if (!Covered(index + Size))
                PutUnder(new Vector2i(index % Size, index / Size + 1), 60);
        }

        foreach (var index in _covered)
        {
            Pixels[index] = (Covered(index - Size), Covered(index + Size)) switch
            {
                (true, true) => _middle,
                (false, false) => _tip,
                (_, false) => _low,
                _ => _lit,
            };
        }

        Uncover();

        foreach (var progress in Suckers)
        {
            var place = Along(limb, across, progress, time);
            place.Y += MathHelper.Lerp(RootWidth, TipWidth, progress) * 0.2f;
            Put(Round(place), _sucker);
        }
    }

    private static Vector2 Along(in Limb limb, Vector2 across, float progress, float time)
    {
        var left = 1f - progress;
        var wave = limb.Wave * MathF.Sin(progress * 5f - time * 3f + limb.Phase) * progress * left * 3f;
        return left * left * limb.Root + 2f * left * progress * limb.Middle + progress * progress * limb.Tip + across * wave;
    }

    private void PaintBody(Vector2i center, Vector2 radius, float time, int seed)
    {
        for (var y = (int) MathF.Floor(-radius.Y * 1.4f); y <= radius.Y * 1.4f; y++)
        {
            for (var x = (int) MathF.Floor(-radius.X * 1.4f); x <= radius.X * 1.4f; x++)
            {
                var place = new Vector2(x, y) / radius;
                var angle = MathF.Atan2(place.Y, place.X);
                var bulge = 0.13f * MathF.Sin(3f * angle + seed + time * 0.9f) + 0.09f * MathF.Sin(5f * angle - seed * 2f - time * 0.6f);
                if (place.Length() <= 1f + Lumps * bulge)
                    Cover(center + new Vector2i(x, y));
            }
        }

        foreach (var index in _covered)
        {
            var place = (new Vector2(index % Size, index / Size) - center) / radius;
            var light = -place.X * 0.5f - place.Y * 0.8f;
            var edge = !Covered(index - 1) || !Covered(index + 1) || !Covered(index - Size);
            Pixels[index] = !Covered(index + Size) ? _rim
                : edge ? light > 0.25f ? _lit : _low
                : light > 0.55f ? _top
                : light > 0.12f ? _lit
                : light > -0.42f ? _middle
                : _low;
        }

        Uncover();
    }

    private void PaintMaw(Vector2i center, float height)
    {
        for (var x = -MawWidth; x <= MawWidth; x++)
        {
            var side = MathF.Abs(x) / (MawWidth + 0.6f);
            var half = Round(height * MathF.Sqrt(1f - side * side));
            for (var y = -half; y <= half; y++)
            {
                Put(center + new Vector2i(x, y), _throat);
            }

            Put(center + new Vector2i(x, half + 1), _rim);
            Put(center + new Vector2i(x, -half - 1), _rim);
            if (half == 0)
                continue;

            var upper = (x & 1) == 0;
            Put(center + new Vector2i(x, upper ? -half : half), Tooth);
            if (half > 2 && (x & 3) <= 1)
                Put(center + new Vector2i(x, upper ? 1 - half : half - 1), upper ? Tooth : ToothShade);
        }
    }

    private void PaintEye(Vector2 place, bool big, Vector2 gaze, bool open)
    {
        var corner = Round(place);
        var right = gaze.X > 0.35f ? 1 : 0;
        if (!big)
        {
            Put(corner, open ? Tooth : _rim);
            if (!open)
                return;

            Put(corner + new Vector2i(1, 0), Tooth);
            Put(corner + new Vector2i(right, 0), Pupil);
            Put(corner + new Vector2i(0, 1), _rim);
            Put(corner + new Vector2i(1, 1), _rim);
            return;
        }

        for (var i = 0; i < 2; i++)
        {
            Put(corner + new Vector2i(i, -1), _rim);
            Put(corner + new Vector2i(i, 2), _rim);
            Put(corner + new Vector2i(-1, i), _rim);
            Put(corner + new Vector2i(2, i), _rim);
            Put(corner + new Vector2i(i, 0), open ? Tooth : _rim);
            Put(corner + new Vector2i(i, 1), open ? EyeShade : _low);
        }

        if (open)
            Put(corner + new Vector2i(right, gaze.Y > 0.35f ? 1 : 0), Pupil);
    }

    private static bool Blinks(float time, int eye)
    {
        return (time * (0.23f + 0.05f * (eye % 4)) + eye * 0.37f) % 1f is > 0.015f and < 0.035f;
    }

    private void Cover(Vector2 center, float radius)
    {
        radius = MathF.Max(0.5f, radius);
        for (var y = (int) MathF.Ceiling(center.Y - radius); y <= center.Y + radius; y++)
        {
            for (var x = (int) MathF.Ceiling(center.X - radius); x <= center.X + radius; x++)
            {
                if ((new Vector2(x, y) - center).LengthSquared() <= radius * radius + 0.35f)
                    Cover(new Vector2i(x, y));
            }
        }

        if (radius <= 0.75f)
            Cover(Round(center));
    }

    private void Cover(Vector2i pixel)
    {
        if (!TryIndex(pixel, out var index) || _mask[index])
            return;

        _mask[index] = true;
        _covered.Add(index);
    }

    private bool Covered(int index)
    {
        return index >= 0 && index < _mask.Length && _mask[index];
    }

    private void Uncover()
    {
        foreach (var index in _covered)
        {
            _mask[index] = false;
        }

        _covered.Clear();
    }

    private void Put(Vector2i pixel, Rgba32 color)
    {
        if (TryIndex(pixel, out var index))
            Pixels[index] = color;
    }

    private void PutUnder(Vector2i pixel, byte alpha)
    {
        if (TryIndex(pixel, out var index) && Pixels[index].A == 0)
            Pixels[index] = new Rgba32(0, 0, 0, alpha);
    }

    private static bool TryIndex(Vector2i pixel, out int index)
    {
        index = pixel.Y * Size + pixel.X;
        return pixel.X is >= 0 and < Size && pixel.Y is >= 0 and < Size;
    }

    private static Vector2 ToScreen(Vector2 vector, float sin, float cos)
    {
        return new Vector2(vector.X * cos - vector.Y * sin, -vector.X * sin - vector.Y * cos) * PixelsPerTile;
    }

    private static Rgba32 Mix(Color from, Color to, float amount)
    {
        return ToPixel(Color.InterpolateBetween(from, to, amount));
    }

    private static Rgba32 ToPixel(Color color)
    {
        return new Rgba32(color.RByte, color.GByte, color.BByte);
    }

    private static int Round(float value)
    {
        return (int) MathF.Floor(value + 0.5f);
    }

    private static Vector2i Round(Vector2 vector)
    {
        return new Vector2i(Round(vector.X), Round(vector.Y));
    }
}
