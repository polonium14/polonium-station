using System.Numerics;
using Content.Shared._EinsteinEngines.Flight;
using Content.Shared._Polonium.WalkAnimation;
using Content.Shared.Buckle.Components;
using Content.Shared.CCVar;
using Content.Shared.Conveyor;
using Content.Shared.Cuffs.Components;
using Content.Shared.Gravity;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Sprinting;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Wieldable.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.Utility;
using Robust.Shared.Configuration;
using Robust.Shared.Graphics.RSI;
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
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    [Dependency] private EntityQuery<BuckleComponent> _buckleQuery;
    [Dependency] private EntityQuery<ConveyedComponent> _conveyedQuery;
    [Dependency] private EntityQuery<CuffableComponent> _cuffableQuery;
    [Dependency] private EntityQuery<FlightComponent> _flightQuery;
    [Dependency] private EntityQuery<HandsComponent> _handsQuery;
    [Dependency] private EntityQuery<HopGaitComponent> _hopQuery;
    [Dependency] private EntityQuery<InputMoverComponent> _moverQuery;
    [Dependency] private EntityQuery<MobMoverComponent> _mobMoverQuery;
    [Dependency] private EntityQuery<PullableComponent> _pullableQuery;
    [Dependency] private EntityQuery<PullerComponent> _pullerQuery;
    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery;
    [Dependency] private EntityQuery<SprinterComponent> _sprinterQuery;
    [Dependency] private EntityQuery<ThrownItemComponent> _thrownQuery;
    [Dependency] private EntityQuery<WieldableComponent> _wieldableQuery;

    /// <summary>
    /// Without movement for this many seconds the mob has stopped, a shorter pause is only network jitter.
    /// </summary>
    private const float StopDelay = 0.1f;

    /// <summary>
    /// How fast a stopped mob finishes its last step, in steps per second.
    /// </summary>
    private const float FinishRate = 4f;

    /// <summary>
    /// How fast the steps of the player's own mob catch up with its footstep sounds.
    /// </summary>
    private const float SoundSyncRate = 8f;

    /// <summary>
    /// A longer jump between frames is a teleport or a lag spike, not walking.
    /// </summary>
    private const float MaxFrameDistance = 1f;

    private const float MinFrameDistance = 0.0001f;
    private const float DefaultStepLength = 2f;
    private const float CrawlStepLength = 1f;
    private const float LimbSwing = 1f;
    private const float SprintLegSwing = 2f;

    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WalkAnimationComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<WalkAnimationComponent, ComponentShutdown>(OnShutdown);

        Subs.CVar(_cfg, CCVars.WalkAnimationEnabled, OnEnabledChanged, true);

        InitializeLayers();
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

        if (!_enabled)
            return;

        var query = EntityQueryEnumerator<WalkAnimationComponent, WalkAnimationStateComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var walk, out var state, out var sprite, out var xform))
        {
            var moved = xform.ParentUid == state.LastParent
                ? (xform.LocalPosition - state.LastPosition).Length()
                : 0f;

            state.LastParent = xform.ParentUid;
            state.LastPosition = xform.LocalPosition;

            var moving = moved is > MinFrameDistance and <= MaxFrameDistance;
            if (!moving && !state.Active)
                continue;

            var gait = GetGait(uid);
            if (gait == WalkGait.None)
            {
                Deactivate((uid, state));
                continue;
            }

            if (moving)
            {
                state.Steps += moved / GetStepLength(uid, gait);
                state.IdleTime = 0f;
                state.Active = true;
                SyncWithFootsteps((uid, state), gait, frameTime);
            }
            else
            {
                state.IdleTime += frameTime;
                if (state.IdleTime > StopDelay && FinishStep(state, frameTime))
                {
                    Deactivate((uid, state));
                    continue;
                }
            }

            var direction = GetDirection(sprite, _transform.GetWorldRotation(xform));
            UpdateLayers((uid, walk, state, sprite), GetPose((uid, walk), gait, state.Steps, direction));
        }
    }

    private WalkGait GetGait(EntityUid uid)
    {
        if ((MetaData(uid).Flags & MetaDataFlags.InContainer) != 0
            || _buckleQuery.TryComp(uid, out var buckle) && buckle.Buckled
            || _flightQuery.TryComp(uid, out var flight) && flight.On
            || _gravity.IsWeightless(uid))
            return WalkGait.None;

        var moves = _moverQuery.TryComp(uid, out var mover) && mover is { CanMove: true, HasDirectionalMovement: true };
        if (_standing.IsDown(uid))
            return moves ? WalkGait.Crawl : WalkGait.None;

        // Carried along by something else.
        if (!moves
            && (_pullableQuery.TryComp(uid, out var pullable) && pullable.BeingPulled
                || _thrownQuery.HasComp(uid)
                || _conveyedQuery.HasComp(uid)))
            return WalkGait.None;

        if (_hopQuery.HasComp(uid))
            return WalkGait.Hop;

        return _sprinterQuery.TryComp(uid, out var sprinter) && sprinter.IsSprinting ? WalkGait.Sprint : WalkGait.Walk;
    }

    /// <summary>
    /// A step is as long as the distance between two footstep sounds, so a foot lands with every sound.
    /// </summary>
    private float GetStepLength(EntityUid uid, WalkGait gait)
    {
        if (gait == WalkGait.Crawl)
            return CrawlStepLength;

        if (!_mobMoverQuery.TryComp(uid, out var mobMover))
            return DefaultStepLength;

        return _moverQuery.TryComp(uid, out var mover) && !mover.Sprinting
            ? mobMover.StepSoundMoveDistanceWalking
            : mobMover.StepSoundMoveDistanceRunning;
    }

    private void SyncWithFootsteps(Entity<WalkAnimationStateComponent> ent, WalkGait gait, float frameTime)
    {
        // Only the player's own footsteps are predicted, the client does not know when others make a sound.
        if (ent.Owner != _player.LocalEntity || gait == WalkGait.Crawl || !_mobMoverQuery.TryComp(ent, out var mobMover))
            return;

        var error = mobMover.StepSoundDistance / GetStepLength(ent, gait) - ent.Comp.Steps;
        error -= MathF.Round(error);
        ent.Comp.Steps += error * MathF.Min(1f, frameTime * SoundSyncRate);
    }

    /// <returns>Whether both feet are on the ground.</returns>
    private static bool FinishStep(WalkAnimationStateComponent state, float frameTime)
    {
        var end = MathF.Ceiling(state.Steps);
        state.Steps = MathF.Min(end, state.Steps + frameTime * FinishRate);
        return state.Steps >= end;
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

        if (gait == WalkGait.Hop && _hopQuery.TryComp(ent, out var hop))
        {
            pose.Body = new Vector2(0f, lift * hop.Height * EyeManager.PixelsPerMeter);
            pose.Tilt = lift * (even ? hop.Tilt : -hop.Tilt);
            return pose;
        }

        // Limbs move by whole pixels, anything else would blur the pixel art.
        var arms = ent.Comp.Arms && !ArmsBusy(ent) ? MathF.Round(lift * LimbSwing) : 0f;
        var legs = ent.Comp.Legs ? MathF.Round(lift * (gait == WalkGait.Sprint ? SprintLegSwing : LimbSwing)) : 0f;
        if (ent.Comp.Bob)
            pose.Body = new Vector2(0f, MathF.Round(lift * LimbSwing));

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
        if (_cuffableQuery.TryComp(uid, out var cuffable) && !cuffable.CanStillInteract
            || _pullerQuery.TryComp(uid, out var puller) && puller.Pulling != null)
            return true;

        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (_wieldableQuery.TryComp(held, out var wieldable) && wieldable.Wielded)
                return true;
        }

        return false;
    }
}
