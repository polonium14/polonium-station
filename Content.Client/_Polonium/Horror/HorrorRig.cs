using System.Numerics;

namespace Content.Client._Polonium.Horror;

/// <summary>
/// Crawl of an eldritch horror: a tentacle grips a spot on the ground, pulls the body and lets go only to reach further ahead.
/// Works in tiles, in the coordinates of whatever the horror crawls on.
/// </summary>
public sealed class HorrorRig
{
    public const int TentacleCount = 6;

    private const float FullReach = 0.52f;
    private const float RestReach = 0.92f;
    private const float MaxStretch = 2f;
    private const float MaxLength = 2.1f;
    private const float FanAngle = 1.15f;
    private const float StepTime = 0.12f;
    private const int MaxSteps = 3;
    private const float MaxJump = 1f;
    private const float MaxLean = 0.09f;
    private const float LaneResort = 0.8f;

    private static readonly float[] Lengths = [1.04f, 0.84f, 1.1f, 0.92f, 1f, 0.8f];

    public struct Tentacle
    {
        public Vector2 Tip;
        public Vector2 From;
        public Vector2 To;
        public float Progress;
        public float Lift;
        public float Lane;
        public float Rest;
        public float Length;

        public float Bend;

        public float Slack;
    }

    public readonly Tentacle[] Tentacles = new Tentacle[TentacleCount];

    private readonly int[] _order = new int[TentacleCount];
    private readonly float[] _side = new float[TentacleCount];

    private Vector2 _lastPosition;
    private Vector2 _laneDirection;
    private Vector2 _velocity;
    private Vector2 _gazeTarget = -Vector2.UnitY;
    private float _nextGlance;
    private float _fidget = 1f;
    private int _nextFidget;
    private bool _tracking;

    public readonly int Seed;

    public float Time { get; private set; }

    public float Crawled { get; private set; }

    public Vector2 Lean { get; private set; }

    public Vector2 Gaze { get; private set; } = -Vector2.UnitY;

    /// <summary>
    /// From 0 on the move to 1 at rest.
    /// </summary>
    public float Calm { get; private set; } = 1f;

    /// <summary>
    /// From 0 alive to 1 sprawled dead.
    /// </summary>
    public float Limp { get; private set; }

    /// <summary>
    /// From 0 upright to 1 pressed to the floor with the tentacles pulled in.
    /// </summary>
    public float Low { get; private set; }

    public float Height { get; private set; }

    private float _reach = FullReach;

    public HorrorRig(int seed = 0)
    {
        Seed = seed;
        for (var i = 0; i < TentacleCount; i++)
        {
            ref var tentacle = ref Tentacles[i];
            tentacle.Rest = -(i + 0.22f * MathF.Sin(seed * 1.7f + i * 2.4f)) / TentacleCount * MathF.Tau - 0.2f;
            tentacle.Length = Lengths[i];
            tentacle.Lane = LaneAt(i);
            tentacle.Bend = RestBend(i);
            tentacle.Slack = 0.5f + 0.55f * ((i * 0.618f + 0.2f) % 1f);
            tentacle.Progress = 1f;
        }
    }

    public void Reset()
    {
        _tracking = false;
    }

    public void Update(float frameTime, Vector2 position, bool dead, float? lowReach = null)
    {
        if (frameTime <= 0f)
            return;

        var step = position - _lastPosition;
        _lastPosition = position;
        if (!_tracking || step.Length() > MaxJump)
        {
            Low = lowReach == null ? 0f : 1f;
            _reach = FullReach * (lowReach ?? 1f);
            Place(position, dead);
            return;
        }

        frameTime = MathF.Min(frameTime, 0.1f);
        Time += frameTime;
        Limp = Approach(Limp, dead ? 1f : 0f, frameTime * 3f);
        Low = Approach(Low, lowReach == null ? 0f : 1f, frameTime * 5f);
        _reach = Approach(_reach, FullReach * (lowReach ?? 1f), frameTime * FullReach * 3f);
        Crawled += step.Length();
        _velocity = Vector2.Lerp(_velocity, step / frameTime, Ease(14f, frameTime));

        var speed = _velocity.Length();
        var moving = speed > 0.2f && !dead;
        var direction = moving ? _velocity / speed : Vector2.Zero;
        Calm = Approach(Calm, moving ? 0f : 1f, frameTime * 4f);

        Look(frameTime, moving, direction);

        if (!moving)
            _laneDirection = Vector2.Zero;
        else if (Vector2.Dot(direction, _laneDirection) < LaneResort)
            SortLanes(position, direction);

        MoveSteps(frameTime, moving);

        if (moving)
            StartSteps(position, direction, speed);
        else if (!dead)
            Settle(position, frameTime);

        KeepInReach(position);
        UpdateLean(position, frameTime);
    }

    public void Settle(float frameTime, float height)
    {
        Height = Approach(Height, height, frameTime * 5f);
    }

    public void Fly(float frameTime, Vector2 position, Vector2 direction, float progress, float height)
    {
        frameTime = MathF.Min(frameTime, 0.1f);
        var step = _tracking ? position - _lastPosition : Vector2.Zero;
        _tracking = true;
        _lastPosition = position;
        Time += frameTime;
        Height = height;
        Calm = Approach(Calm, 0f, frameTime * 8f);
        Low = Approach(Low, 0f, frameTime * 8f);
        _reach = Approach(_reach, FullReach, frameTime * FullReach * 6f);
        _gazeTarget = direction;
        Gaze = direction;

        var side = new Vector2(-direction.Y, direction.X);
        var ahead = -1.5f + 2.7f * progress * progress * (3f - 2f * progress);
        foreach (ref var tentacle in Tentacles.AsSpan())
        {
            var spread = side * tentacle.Lane * (0.35f + 0.4f * progress);
            var target = position + (direction * ahead * tentacle.Length + spread) * FullReach;
            tentacle.Tip = Vector2.Lerp(tentacle.Tip + step, target, Ease(16f, frameTime));
            tentacle.Bend = Approach(tentacle.Bend, tentacle.Lane < 0f ? -0.6f : 0.6f, frameTime * 8f);
            tentacle.Progress = 1f;
            tentacle.Lift = 0f;
        }

        UpdateLean(position, frameTime);
    }

    private void Place(Vector2 position, bool dead)
    {
        _tracking = true;
        _velocity = Vector2.Zero;
        Lean = Vector2.Zero;
        Calm = 1f;
        Limp = dead ? 1f : 0f;
        foreach (ref var tentacle in Tentacles.AsSpan())
        {
            tentacle.Tip = position + RestOffset(tentacle);
            tentacle.Progress = 1f;
            tentacle.Lift = 0f;
        }
    }

    private void Look(float frameTime, bool moving, Vector2 direction)
    {
        _nextGlance -= frameTime;
        if (moving)
        {
            _gazeTarget = direction;
        }
        else if (_nextGlance <= 0f)
        {
            var (sin, cos) = MathF.SinCos(MathF.Sin(Time * 7.7f + Seed) * MathF.PI);
            _gazeTarget = new Vector2(cos, sin);
            _nextGlance = 0.9f + 1.6f * MathF.Abs(MathF.Sin(Time * 3.3f));
        }

        Gaze = Vector2.Lerp(Gaze, _gazeTarget, Ease(9f, frameTime));
    }

    private void SortLanes(Vector2 position, Vector2 direction)
    {
        _laneDirection = direction;
        var left = new Vector2(-direction.Y, direction.X);
        for (var i = 0; i < TentacleCount; i++)
        {
            _order[i] = i;
            _side[i] = Vector2.Dot(Tentacles[i].Tip - position, left);
        }

        Array.Sort(_side, _order);
        for (var i = 0; i < TentacleCount; i++)
        {
            Tentacles[_order[i]].Lane = LaneAt(i);
        }
    }

    private void MoveSteps(float frameTime, bool moving)
    {
        for (var i = 0; i < TentacleCount; i++)
        {
            ref var tentacle = ref Tentacles[i];
            var bend = moving ? tentacle.Lane < 0f ? -1f : 1f : RestBend(i);
            tentacle.Bend = Approach(tentacle.Bend, bend, frameTime * 5f);
            if (tentacle.Progress >= 1f)
                continue;

            tentacle.Progress = MathF.Min(1f, tentacle.Progress + frameTime / StepTime);
            var eased = tentacle.Progress * tentacle.Progress * (3f - 2f * tentacle.Progress);
            tentacle.Tip = Vector2.Lerp(tentacle.From, tentacle.To, eased);
            tentacle.Lift = MathF.Sin(tentacle.Progress * MathF.PI);
        }
    }

    private void StartSteps(Vector2 position, Vector2 direction, float speed)
    {
        var stepping = 0;
        foreach (ref var tentacle in Tentacles.AsSpan())
        {
            if (tentacle.Progress < 1f)
                stepping++;
        }

        while (stepping < MaxSteps)
        {
            var worst = -1;
            var worstStrain = 1f;
            for (var i = 0; i < TentacleCount; i++)
            {
                ref var tentacle = ref Tentacles[i];
                if (tentacle.Progress < 1f)
                    continue;

                var offset = tentacle.Tip - position;
                var strain = MathF.Max(-Vector2.Dot(offset, direction) / (_reach * tentacle.Slack), offset.Length() / (_reach * MaxStretch));
                if (strain <= worstStrain)
                    continue;

                worst = i;
                worstStrain = strain;
            }

            if (worst < 0)
                return;

            ref var stepper = ref Tentacles[worst];
            var reach = _reach * (1.5f - 0.4f * MathF.Abs(stepper.Lane)) * (0.5f + 0.5f * stepper.Length);
            Step(ref stepper, position + Rotate(direction, stepper.Lane * FanAngle) * reach + direction * speed * StepTime);
            stepping++;
        }
    }

    private void Settle(Vector2 position, float frameTime)
    {
        var stepping = 0;
        foreach (ref var tentacle in Tentacles.AsSpan())
        {
            if (tentacle.Progress < 1f)
            {
                stepping++;
                continue;
            }

            if (stepping >= 2)
                continue;

            var home = position + RestOffset(tentacle);
            if ((tentacle.Tip - home).Length() < _reach * 0.4f)
                continue;

            Step(ref tentacle, home);
            stepping++;
        }

        _fidget -= frameTime;
        if (_fidget > 0f || stepping > 0)
            return;

        _nextFidget = (_nextFidget + 5) % TentacleCount;
        ref var fidgeting = ref Tentacles[_nextFidget];
        var shift = Rotate(RestOffset(fidgeting), 0.35f * MathF.Sin(Time * 5.3f));
        Step(ref fidgeting, position + shift * (1f + 0.16f * MathF.Sin(Time * 3.1f)));
        _fidget = 0.6f + 0.6f * MathF.Abs(MathF.Sin(Time * 1.9f));
    }

    private void KeepInReach(Vector2 position)
    {
        foreach (ref var tentacle in Tentacles.AsSpan())
        {
            var offset = tentacle.Tip - position;
            var length = offset.Length();
            if (length > _reach * MaxLength)
                tentacle.Tip = position + offset / length * _reach * MaxLength;
        }
    }

    private void UpdateLean(Vector2 position, float frameTime)
    {
        var pull = Vector2.Zero;
        foreach (ref var tentacle in Tentacles.AsSpan())
        {
            pull += (tentacle.Tip - position) * (tentacle.Progress < 1f ? 0.35f : 1f);
        }

        pull *= 0.3f / TentacleCount;
        if (pull.Length() > MaxLean)
            pull = pull / pull.Length() * MaxLean;

        Lean = Vector2.Lerp(Lean, pull, Ease(10f, frameTime));
    }

    private static void Step(ref Tentacle tentacle, Vector2 target)
    {
        tentacle.From = tentacle.Tip;
        tentacle.To = target;
        tentacle.Progress = 0f;
    }

    private Vector2 RestOffset(in Tentacle tentacle)
    {
        var (sin, cos) = MathF.SinCos(tentacle.Rest);
        return new Vector2(cos, sin) * _reach * RestReach * tentacle.Length;
    }

    private static float LaneAt(int index)
    {
        return index / (TentacleCount - 1f) * 2f - 1f;
    }

    private static float RestBend(int index)
    {
        return index % 2 == 0 ? -1f : 1f;
    }

    private static Vector2 Rotate(Vector2 vector, float angle)
    {
        var (sin, cos) = MathF.SinCos(angle);
        return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
    }

    private static float Approach(float value, float target, float step)
    {
        return value < target ? MathF.Min(target, value + step) : MathF.Max(target, value - step);
    }

    private static float Ease(float rate, float frameTime)
    {
        return 1f - MathF.Exp(-rate * frameTime);
    }
}
