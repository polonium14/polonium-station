using System.Numerics;
using Content.Shared._Polonium.Xenobiology;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Shared.Animations;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.Client._Polonium.Xenobiology;

/// <summary>
/// Draws the tube through which a xenobiology console moves slimes, monkeys and potions.
/// </summary>
public sealed partial class XenobiologyTubeSystem : EntitySystem
{
    private const string AnimationKey = "xenobiology-tube";

    private static readonly EntProtoId TubePrototype = "EffectXenobiologyTube";
    private static readonly EntProtoId ClonePrototype = "ClientsideClone";

    /// <summary>
    /// How long the tube takes to come down or go back up, and how long the cargo takes to go through it.
    /// </summary>
    private const float TubeTime = 0.15f;
    private const float CargoTime = 0.3f;

    /// <summary>
    /// How high above the floor the cargo disappears.
    /// </summary>
    private const float CargoHeight = 1f;

    private static readonly Vector2 TubeHidden = new(0f, 1f);
    private static readonly Vector2 TubeShown = Vector2.Zero;

    [Dependency] private AnimationPlayerSystem _animation = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<XenobiologyTubeEvent>(OnTube);
    }

    private void OnTube(XenobiologyTubeEvent args)
    {
        var coordinates = GetCoordinates(args.Coordinates);
        if (!coordinates.IsValid(EntityManager))
            return;

        ShowTube(coordinates);

        if (!TryGetEntity(args.Cargo, out var cargo) || !TryComp<SpriteComponent>(cargo, out var sprite))
            return;

        // What went into the console is out of sight already, so a copy of it goes up the tube.
        if (args.Sucking)
            ShowSucked((cargo.Value, sprite), coordinates);
        else
            ShowSpat(cargo.Value, sprite.Color);
    }

    private void ShowTube(EntityCoordinates coordinates)
    {
        var tube = Spawn(TubePrototype, coordinates);
        Play(tube, new Animation
        {
            Length = TimeSpan.FromSeconds(TubeTime * 2 + CargoTime),
            AnimationTracks =
            {
                MakeTrack(nameof(SpriteComponent.Offset), (TubeHidden, 0f), (TubeShown, TubeTime), (TubeShown, CargoTime), (TubeHidden, TubeTime)),
                MakeTrack(nameof(SpriteComponent.Color), (Color.Transparent, 0f), (Color.White, TubeTime), (Color.White, CargoTime), (Color.Transparent, TubeTime)),
            },
        });
    }

    private void ShowSucked(Entity<SpriteComponent> cargo, EntityCoordinates coordinates)
    {
        var clone = Spawn(ClonePrototype, coordinates);
        var sprite = Comp<SpriteComponent>(clone);
        _sprite.CopySprite(cargo.AsNullable(), (clone, sprite));
        _sprite.SetVisible((clone, sprite), true);
        EnsureComp<TimedDespawnComponent>(clone).Lifetime = TubeTime + CargoTime;

        var top = new Vector2(0f, CargoHeight);
        Play(clone, new Animation
        {
            Length = TimeSpan.FromSeconds(TubeTime + CargoTime),
            AnimationTracks =
            {
                MakeTrack(nameof(SpriteComponent.Offset), (Vector2.Zero, 0f), (Vector2.Zero, TubeTime), (top, CargoTime)),
                MakeTrack(nameof(SpriteComponent.Color), (sprite.Color, 0f), (sprite.Color, TubeTime), (sprite.Color.WithAlpha(0f), CargoTime)),
            },
        });
    }

    private void ShowSpat(EntityUid cargo, Color color)
    {
        var top = new Vector2(0f, CargoHeight);
        Play(cargo, new Animation
        {
            Length = TimeSpan.FromSeconds(TubeTime + CargoTime),
            AnimationTracks =
            {
                MakeTrack(nameof(SpriteComponent.Offset), (top, 0f), (top, TubeTime), (Vector2.Zero, CargoTime)),
                MakeTrack(nameof(SpriteComponent.Color), (color.WithAlpha(0f), 0f), (color.WithAlpha(0f), TubeTime), (color, CargoTime)),
            },
        });
    }

    private void Play(EntityUid uid, Animation animation)
    {
        // A slime let out right after another one can still be on its way down.
        var player = EnsureComp<AnimationPlayerComponent>(uid);
        if (!_animation.HasRunningAnimation(uid, player, AnimationKey))
            _animation.Play((uid, player), animation, AnimationKey);
    }

    private static AnimationTrackComponentProperty MakeTrack(string property, params (object Value, float Time)[] frames)
    {
        var track = new AnimationTrackComponentProperty
        {
            ComponentType = typeof(SpriteComponent),
            Property = property,
            InterpolationMode = AnimationInterpolationMode.Linear,
        };
        foreach (var (value, time) in frames)
        {
            track.KeyFrames.Add(new AnimationTrackProperty.KeyFrame(value, time));
        }

        return track;
    }
}
