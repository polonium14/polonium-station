using System.Numerics;
using Content.Shared._Polonium.Aquarian;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.Aquarian;

/// <summary>
/// Draws the fish that was picked in the character editor on the dome item, and shows on the item as well as on the body
/// whether the fish is swimming, flopping about or dead and how much water it has.
/// </summary>
public sealed partial class AquariumDomeVisualsSystem : EntitySystem
{
    [Dependency] private MarkingManager _marking = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    /// <summary>
    /// The layers of a fish marking: water below, then the fish, then the collar in front of it.
    /// </summary>
    private const int WaterIndex = 0;
    private const int FishIndex = 1;

    private const string StatePrefix = "fish_";
    private const string FlopPrefix = "fish_flop_";
    private const string DeadPrefix = "fish_dead_";
    private const float LowWaterAlpha = 0.45f;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        // The markings of the body are rebuilt by VisualBodySystem whenever its state changes, so there is no single
        // event to hook into. There are only as many domes as aquarians in view, and an unchanged layer is left alone.
        var query = EntityQueryEnumerator<AquariumDomeComponent, OrganComponent, VisualOrganMarkingsComponent>();
        while (query.MoveNext(out var uid, out var dome, out var organ, out var markings))
        {
            var drawn = markings.Markings;
            if (!drawn.TryGetValue(HumanoidVisualLayers.HeadTop, out var list)
                || list.Count == 0
                || !_marking.TryGetMarking(list[0], out var marking)
                || marking.Sprites.Count <= FishIndex)
                continue;

            if (organ.Body is { } body)
                UpdateBody(body, dome, list[0], marking);
            else
                UpdateItem(uid, dome, list[0], marking);
        }
    }

    private void UpdateBody(EntityUid body, AquariumDomeComponent dome, Marking marking, MarkingPrototype proto)
    {
        if (!TryComp<SpriteComponent>(body, out var sprite))
            return;

        var state = proto.Sprites[FishIndex].GetLayerStateId();
        if (_sprite.LayerMapTryGet((body, sprite), proto.Sprites[FishIndex].GetLayerID(proto.ID), out var fish, false))
            SetState((body, sprite), fish, dome.FishDead ? state.Replace(StatePrefix, DeadPrefix) : state);

        if (_sprite.LayerMapTryGet((body, sprite), proto.Sprites[WaterIndex].GetLayerID(proto.ID), out var water, false))
            SetWater((body, sprite), water, dome, GetColor(marking, WaterIndex));
    }

    private void UpdateItem(EntityUid uid, AquariumDomeComponent dome, Marking marking, MarkingPrototype proto)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite)
            || !_sprite.LayerMapTryGet((uid, sprite), AquariumDomeLayers.Water, out var water, false)
            || !_sprite.LayerMapTryGet((uid, sprite), AquariumDomeLayers.Fish, out var fish, false)
            || !_sprite.LayerMapTryGet((uid, sprite), AquariumDomeLayers.Glass, out var glass, false))
            return;

        var state = proto.Sprites[FishIndex].GetLayerStateId();
        if (dome.FishDead)
            state = state.Replace(StatePrefix, DeadPrefix);
        else if (!dome.HasDome && dome.WaterLevel == AquariumWaterLevel.None)
            state = state.Replace(StatePrefix, FlopPrefix);

        SetState((uid, sprite), fish, state);
        SetColor((uid, sprite), fish, GetColor(marking, FishIndex));
        SetWater((uid, sprite), water, dome, GetColor(marking, WaterIndex));
        SetVisible((uid, sprite), glass, dome.HasDome);

        // The swimming fish is drawn at the height of a head, the dome lies on the floor.
        var offset = state.StartsWith(FlopPrefix) || state.StartsWith(DeadPrefix) ? Vector2.Zero : dome.ItemFishOffset;
        if (sprite[fish] is SpriteComponent.Layer layer && layer.Offset != offset)
            _sprite.LayerSetOffset((uid, sprite), fish, offset);
    }

    private static Color GetColor(Marking marking, int index)
    {
        return index < marking.MarkingColors.Count ? marking.MarkingColors[index] : Color.White;
    }

    private void SetWater(Entity<SpriteComponent?> ent, int index, AquariumDomeComponent dome, Color color)
    {
        SetVisible(ent, index, dome.HasDome && dome.WaterLevel != AquariumWaterLevel.None);
        SetColor(ent, index, dome.WaterLevel == AquariumWaterLevel.Low ? color.WithAlpha(LowWaterAlpha) : color);
    }

    private void SetState(Entity<SpriteComponent?> ent, int index, RSI.StateId state)
    {
        if (_sprite.LayerGetRsiState(ent, index) != state)
            _sprite.LayerSetRsiState(ent, index, state);
    }

    private void SetColor(Entity<SpriteComponent?> ent, int index, Color color)
    {
        if (ent.Comp![index].Color != color)
            _sprite.LayerSetColor(ent, index, color);
    }

    private void SetVisible(Entity<SpriteComponent?> ent, int index, bool visible)
    {
        if (ent.Comp![index].Visible != visible)
            _sprite.LayerSetVisible(ent, index, visible);
    }
}
