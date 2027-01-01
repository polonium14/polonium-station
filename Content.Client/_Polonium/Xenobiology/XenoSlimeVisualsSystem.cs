using System.Numerics;
using Content.Client.DamageState;
using Content.Shared._Polonium.Xenobiology;
using Robust.Client.Animations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Animations;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Xenobiology;

/// <summary>
/// Draws a slime in the colours of its breed and shows it feeding.
/// </summary>
public sealed partial class XenoSlimeVisualsSystem : SharedXenoSlimeSystem
{
    private const string FeedAnimation = "xeno-slime-feed";

    private static readonly ResPath BabySprite = new("_Polonium/Xenobiology/Mobs/slime_baby.rsi");
    private static readonly ResPath AdultSprite = new("_Polonium/Xenobiology/Mobs/slime_adult.rsi");

    [Dependency] private AnimationPlayerSystem _animation = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoSlimeComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<XenoSlimeComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<XenoSlimeComponent, AnimationCompletedEvent>(OnAnimationCompleted);
    }

    private void OnStartup(Entity<XenoSlimeComponent> ent, ref ComponentStartup args)
    {
        UpdateVisuals(ent);
    }

    private void OnState(Entity<XenoSlimeComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateVisuals(ent);
        UpdateFeeding(ent);
    }

    private void UpdateVisuals(Entity<XenoSlimeComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite)
            || !_prototype.Resolve(ent.Comp.Breed, out var breed)
            || !_sprite.LayerMapTryGet((ent, sprite), DamageStateVisualLayers.Base, out var layer, false))
        {
            return;
        }

        var custom = ent.Comp.Stage == XenoSlimeStage.Baby ? breed.BabySprite : breed.AdultSprite;
        var usual = ent.Comp.Stage == XenoSlimeStage.Baby ? BabySprite : AdultSprite;
        _sprite.LayerSetRsi((ent, sprite), layer, custom ?? usual);
        _sprite.LayerSetColor((ent, sprite), layer, custom == null ? breed.Color : Color.White);
        _sprite.LayerSetScale((ent, sprite), layer, new Vector2(ent.Comp.StageScale.GetValueOrDefault(ent.Comp.Stage, 1f)));
        if (breed.Shader is { } shader)
            sprite.LayerSetShader(layer, shader);
        else
            sprite.LayerSetShader(layer, null, null);
    }

    private void UpdateFeeding(Entity<XenoSlimeComponent> ent)
    {
        if (ent.Comp.Victim == null)
            _animation.Stop(ent.Owner, FeedAnimation);
        else if (!_animation.HasRunningAnimation(ent, FeedAnimation))
            _animation.Play(ent, MakeFeedAnimation(), FeedAnimation);
    }

    private void OnAnimationCompleted(Entity<XenoSlimeComponent> ent, ref AnimationCompletedEvent args)
    {
        if (args.Key == FeedAnimation && args.Finished && ent.Comp.Victim != null)
            _animation.Play(ent, MakeFeedAnimation(), FeedAnimation);
    }

    private static Animation MakeFeedAnimation()
    {
        return new Animation
        {
            Length = TimeSpan.FromSeconds(1),
            AnimationTracks =
            {
                new AnimationTrackComponentProperty
                {
                    ComponentType = typeof(SpriteComponent),
                    Property = nameof(SpriteComponent.Offset),
                    InterpolationMode = AnimationInterpolationMode.Linear,
                    KeyFrames =
                    {
                        new AnimationTrackProperty.KeyFrame(Vector2.Zero, 0f),
                        new AnimationTrackProperty.KeyFrame(new Vector2(0f, -0.08f), 0.3f),
                        new AnimationTrackProperty.KeyFrame(Vector2.Zero, 0.3f),
                    },
                },
            },
        };
    }
}
