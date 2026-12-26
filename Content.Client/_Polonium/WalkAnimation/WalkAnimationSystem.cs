using System.Numerics;
using Content.Shared._Polonium.WalkAnimation;
using Content.Shared.Buckle;
using Content.Shared.CCVar;
using Content.Shared.Conveyor;
using Content.Shared.Cuffs.Components;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Sprinting;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Wieldable.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.Utility;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.WalkAnimation;

/// <summary>
/// Swings the arms and legs of walking humanoids, clothes included, in time with their footsteps.
/// </summary>
public sealed partial class WalkAnimationSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    [Dependency] private EntityQuery<ConveyedComponent> _conveyedQuery;
    [Dependency] private EntityQuery<CuffableComponent> _cuffableQuery;
    [Dependency] private EntityQuery<HopGaitComponent> _hopQuery;
    [Dependency] private EntityQuery<InputMoverComponent> _moverQuery;
    [Dependency] private EntityQuery<MobMoverComponent> _mobMoverQuery;
    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery;
    [Dependency] private EntityQuery<SprinterComponent> _sprinterQuery;
    [Dependency] private EntityQuery<ThrownItemComponent> _thrownQuery;
    [Dependency] private EntityQuery<WieldableComponent> _wieldableQuery;

    /// <summary>
    /// Without movement for this many seconds the mob has stopped, a shorter pause is only network jitter.
    /// </summary>
    private const float StopDelay = 0.1f;

    /// <summary>
    /// How fast a stopped mob finishes its last step at least, in steps per second.
    /// </summary>
    private const float FinishRate = 1.5f;

    /// <summary>
    /// How fast the measured speed follows the real one, which is uneven from frame to frame.
    /// </summary>
    private const float SpeedSmoothing = 30f;

    /// <summary>
    /// Anything faster, in tiles per second, is a teleport and not walking.
    /// </summary>
    private const float MaxSpeed = 20f;

    /// <summary>
    /// Anything slower, in tiles per second, is a mob that stands still and only trembles from physics.
    /// </summary>
    private const float MinSpeed = 0.1f;

    private const float DefaultStepLength = 2f;
    private const float CrawlStepLength = 1f;
    private const float SprintLegSwing = 2f;

    private bool _enabled;

    private enum WalkGait : byte
    {
        None,
        Crawl,
        Walk,
        Sprint,
    }

    public override void Initialize()
    {
        base.Initialize();

        // Mobs only get their smoothed position there, before that they are where the last tick has put them.
        UpdatesAfter.Add(typeof(TransformSystem));

        SubscribeLocalEvent<WalkAnimationComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<WalkAnimationComponent, ComponentShutdown>(OnShutdown);

        Subs.CVar(_cfg, CCVars.WalkAnimationEnabled, OnEnabledChanged, true);
    }

    private void OnStartup(Entity<WalkAnimationComponent> ent, ref ComponentStartup args)
    {
        EnsureComp<WalkAnimationStateComponent>(ent);
    }

    private void OnShutdown(Entity<WalkAnimationComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<WalkAnimationStateComponent>(ent, out var state))
            return;

        Deactivate((ent, state));
        RemComp(ent, state);
    }

    private void OnEnabledChanged(bool enabled)
    {
        _enabled = enabled;
        if (enabled)
            return;

        var query = EntityQueryEnumerator<WalkAnimationStateComponent>();
        while (query.MoveNext(out var uid, out var state))
        {
            Deactivate((uid, state));
        }
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!_enabled || frameTime <= 0f)
            return;

        var query = EntityQueryEnumerator<WalkAnimationComponent, WalkAnimationStateComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var walk, out var state, out var sprite, out var xform))
        {
            var moved = GetMoved(state, xform.Coordinates, frameTime);
            var steered = IsSteered(uid);
            if (moved == 0f && !state.Active)
            {
                state.Steered = false;
                continue;
            }

            // Whoever let go of the keys only slides to a halt, that is not worth another step.
            state.Steered |= steered;
            var stopping = state.Steered && !steered;
            if (stopping && !state.Active)
                continue;

            var gait = GetGait(uid, steered);
            if (gait == WalkGait.None || !AddSteps((uid, state), gait, moved, stopping, frameTime))
            {
                Deactivate((uid, state));
                continue;
            }

            var direction = GetDirection(sprite, _transform.GetWorldRotation(xform));
            UpdateLayers((uid, state, sprite), GetPose((uid, walk), gait, state.Steps, direction), walk.LegTop);
        }
    }

    private static float GetMoved(WalkAnimationStateComponent state, EntityCoordinates coordinates, float frameTime)
    {
        var last = state.LastCoordinates;
        state.LastCoordinates = coordinates;
        if (coordinates.EntityId != last.EntityId)
            return 0f;

        var moved = (coordinates.Position - last.Position).Length();
        return moved > MinSpeed * frameTime && moved < MaxSpeed * frameTime ? moved : 0f;
    }

    private bool IsSteered(EntityUid uid)
    {
        return _moverQuery.TryComp(uid, out var mover) && mover is { CanMove: true, HasDirectionalMovement: true };
    }

    private WalkGait GetGait(EntityUid uid, bool steered)
    {
        if (_container.IsEntityInContainer(uid) || _buckle.IsBuckled(uid) || _gravity.IsWeightless(uid))
            return WalkGait.None;

        if (_standing.IsDown(uid))
            return steered ? WalkGait.Crawl : WalkGait.None;

        // Carried along by something else.
        if (!steered && (_pulling.IsPulled(uid) || _thrownQuery.HasComp(uid) || _conveyedQuery.HasComp(uid)))
            return WalkGait.None;

        return _sprinterQuery.TryComp(uid, out var sprinter) && sprinter.IsSprinting ? WalkGait.Sprint : WalkGait.Walk;
    }

    /// <returns>False once the mob stands still with both feet on the ground.</returns>
    private bool AddSteps(Entity<WalkAnimationStateComponent> ent, WalkGait gait, float moved, bool stopping, float frameTime)
    {
        var state = ent.Comp;
        state.IdleTime = moved == 0f ? state.IdleTime + frameTime : 0f;
        state.Speed += (moved / frameTime - state.Speed) * MathF.Min(1f, frameTime * SpeedSmoothing);
        stopping |= state.IdleTime > StopDelay;

        _mobMoverQuery.TryComp(ent, out var mobMover);
        var length = GetStepLength(ent, gait, mobMover);

        // The last step does not slow down together with the mob, or it would hang in the air.
        state.StepRate = stopping ? MathF.Max(state.StepRate, FinishRate) : state.Speed / length;
        var landing = MathF.Floor(state.Steps) + 1f;
        state.Steps += state.StepRate * frameTime;
        var landed = state.Steps >= landing;

        // Only the player's own footsteps are predicted, the server decides when others make a sound.
        if (mobMover != null && gait != WalkGait.Crawl && ent.Owner == _player.LocalEntity)
            SyncFootstepSound(mobMover, length, landed, stopping);

        return !landed || !stopping;
    }

    private float GetStepLength(EntityUid uid, WalkGait gait, MobMoverComponent? mobMover)
    {
        if (gait == WalkGait.Crawl)
            return CrawlStepLength;

        if (mobMover == null)
            return DefaultStepLength;

        // The distance between two footstep sounds.
        return _moverQuery.TryComp(uid, out var mover) && !mover.Sprinting
            ? mobMover.StepSoundMoveDistanceWalking
            : mobMover.StepSoundMoveDistanceRunning;
    }

    /// <summary>
    /// Makes the footstep sound play when a foot lands, instead of whenever the mob has moved far enough.
    /// </summary>
    private static void SyncFootstepSound(MobMoverComponent mobMover, float length, bool landed, bool stopping)
    {
        if (landed)
            mobMover.StepSoundDistance = stopping ? 0f : length;
        else if (mobMover.StepSoundDistance < length) // Otherwise the sound of the last landing still waits for its tick.
            mobMover.StepSoundDistance = 0f;
    }

    /// <summary>
    /// Direction the sprite is drawn in, the same way the renderer picks it. Uses the main eye, so a viewport
    /// with a differently rotated eye can show the limbs a pixel off.
    /// </summary>
    private RsiDirection GetDirection(SpriteComponent sprite, Angle worldRotation)
    {
        return sprite.EnableDirectionOverride
            ? sprite.DirectionOverride.Convert(RsiDirectionType.Dir4)
            : SpriteComponent.Layer.GetDirection(RsiDirectionType.Dir4, (worldRotation + _eye.CurrentEye.Rotation).Reduced().FlipPositive());
    }

    private WalkPose GetPose(Entity<WalkAnimationComponent> ent, WalkGait gait, float steps, RsiDirection direction)
    {
        var step = MathF.Floor(steps);
        var even = step % 2 == 0;
        var lift = MathF.Sin((steps - step) * MathF.PI);
        var pose = new WalkPose { Direction = direction };

        if (gait != WalkGait.Crawl && _hopQuery.TryComp(ent, out var hop))
        {
            pose.Body = new Vector2(0f, lift * hop.Height * EyeManager.PixelsPerMeter);
            pose.Tilt = lift * (even ? hop.Tilt : -hop.Tilt);
            return pose;
        }

        // Limbs move by whole pixels, anything else would blur the pixel art.
        var swing = MathF.Round(lift);
        var arms = swing != 0f && ent.Comp.Arms && !ArmsBusy(ent) ? swing : 0f;
        var legs = gait == WalkGait.Sprint ? MathF.Round(lift * SprintLegSwing) : swing;
        if (!ent.Comp.Legs)
            legs = 0f;
        if (ent.Comp.Bob)
            pose.Body = new Vector2(0f, swing);

        if (direction is RsiDirection.East or RsiDirection.West)
        {
            var forward = new Vector2(even == (direction == RsiDirection.East) ? 1f : -1f, 0f);
            pose.LegA = forward * legs;
            pose.LegB = -forward * legs;
            pose.ArmA = -forward * arms;
        }
        else if (even)
        {
            pose.LegA = new Vector2(0f, legs);
            pose.ArmB = new Vector2(0f, arms);
        }
        else
        {
            pose.LegB = new Vector2(0f, legs);
            pose.ArmA = new Vector2(0f, arms);
        }

        return pose;
    }

    private bool ArmsBusy(EntityUid uid)
    {
        if (_pulling.IsPulling(uid) || _cuffableQuery.TryComp(uid, out var cuffable) && !cuffable.CanStillInteract)
            return true;

        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (_wieldableQuery.TryComp(held, out var wieldable) && wieldable.Wielded)
                return true;
        }

        return false;
    }
}
