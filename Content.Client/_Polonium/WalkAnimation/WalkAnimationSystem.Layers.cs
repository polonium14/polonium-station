using System.Linq;
using System.Numerics;
using Content.Client.DisplacementMap;
using Content.Client.Inventory;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.WalkAnimation;

public sealed partial class WalkAnimationSystem
{
    [Dependency] private EntityQuery<HandsComponent> _handsQuery;
    [Dependency] private EntityQuery<InventorySlotsComponent> _slotsQuery;

    private static readonly ProtoId<ShaderPrototype> WalkShader = "PoloniumWalkAnimation";
    private static readonly ProtoId<ShaderPrototype> Displaced = "DisplacedDraw";
    private static readonly ProtoId<ShaderPrototype> Shaded = "shaded";

    private static readonly Dictionary<string, WalkPart> SlotParts = new()
    {
        { "jumpsuit", WalkPart.Torso },
        { "outerClothing", WalkPart.Torso },
        { "gloves", WalkPart.Gloves },
        { "shoes", WalkPart.Shoes },
    };

    private readonly Stack<ShaderInstance> _shaders = new();

    private void UpdateLayers(Entity<WalkAnimationStateComponent, SpriteComponent> ent, WalkPose pose, int legTop)
    {
        var (uid, state, sprite) = ent;
        var changed = pose != state.Pose;
        state.Pose = pose;

        // Clothes and held items that change on the way always come with new layers.
        if (!HasSameLayers(state.Layers, sprite.LayerData))
        {
            BorrowLayers((uid, sprite), state.Layers);
            changed = true;
        }

        for (var i = 0; i < state.Layers.Count; i++)
        {
            var walked = state.Layers[i];
            MoveLayer(walked, pose, changed);
            UpdateShader(sprite, i, walked, pose, legTop, changed);
        }
    }

    private static bool HasSameLayers(List<WalkLayer> walked, IReadOnlyList<SpriteComponent.Layer> layers)
    {
        if (walked.Count != layers.Count)
            return false;

        for (var i = 0; i < walked.Count; i++)
        {
            if (walked[i].Layer != layers[i])
                return false;
        }

        return true;
    }

    private void BorrowLayers(Entity<SpriteComponent> sprite, List<WalkLayer> layers)
    {
        var known = layers.ToDictionary(walked => walked.Layer);
        var parts = GetParts(sprite);

        layers.Clear();
        for (var i = 0; i < parts.Count; i++)
        {
            var layer = sprite.Comp.LayerData[i];
            layers.Add(known.Remove(layer, out var walked) ? walked : new WalkLayer(layer, parts[i]));
        }

        foreach (var gone in known.Values)
        {
            ReturnShader(gone);
        }
    }

    private List<WalkPart> GetParts(Entity<SpriteComponent> sprite)
    {
        var parts = Enumerable.Repeat(WalkPart.None, sprite.Comp.LayerData.Count).ToList();
        foreach (var layer in Enum.GetValues<HumanoidVisualLayers>())
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), layer, out var index, false))
                parts[index] = GetBodyPart(layer);
        }

        // Markings and damage are drawn right after the body part they belong to.
        for (var i = 1; i < parts.Count; i++)
        {
            if (parts[i] == WalkPart.None)
                parts[i] = parts[i - 1];
        }

        if (_slotsQuery.TryComp(sprite, out var slots))
        {
            foreach (var (slot, keys) in slots.VisualLayerKeys)
            {
                SetParts(sprite, parts, keys, SlotParts.GetValueOrDefault(slot, WalkPart.Still));
            }
        }

        if (_handsQuery.TryComp(sprite, out var hands))
        {
            foreach (var (location, keys) in hands.RevealedLayers)
            {
                SetParts(sprite, parts, keys, GetHeldPart(location));
            }
        }

        return parts;
    }

    private void SetParts(Entity<SpriteComponent> sprite, List<WalkPart> parts, HashSet<string> keys, WalkPart part)
    {
        foreach (var key in keys)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var index, false))
                parts[index] = part;
        }
    }

    private static WalkPart GetHeldPart(HandLocation location)
    {
        return location switch
        {
            HandLocation.Right => WalkPart.RightArm,
            HandLocation.Left => WalkPart.LeftArm,
            _ => WalkPart.Still,
        };
    }

    private static WalkPart GetBodyPart(HumanoidVisualLayers layer)
    {
        switch (layer)
        {
            case HumanoidVisualLayers.Chest:
            case HumanoidVisualLayers.UndergarmentTop:
            case HumanoidVisualLayers.UndergarmentBottom:
                return WalkPart.Torso;
            case HumanoidVisualLayers.RArm:
            case HumanoidVisualLayers.RHand:
                return WalkPart.RightArm;
            case HumanoidVisualLayers.LArm:
            case HumanoidVisualLayers.LHand:
                return WalkPart.LeftArm;
            case HumanoidVisualLayers.RLeg:
            case HumanoidVisualLayers.RFoot:
                return WalkPart.RightLeg;
            case HumanoidVisualLayers.LLeg:
            case HumanoidVisualLayers.LFoot:
                return WalkPart.LeftLeg;
            default:
                return WalkPart.Still;
        }
    }

    private void MoveLayer(WalkLayer walked, WalkPose pose, bool changed)
    {
        var layer = walked.Layer;
        if (!changed && layer.Offset == walked.Offset && layer.Rotation == walked.Rotation)
            return;

        // Something else moved the layer in the meantime.
        if (!layer.Offset.EqualsApprox(walked.Offset))
            walked.BaseOffset = layer.Offset;
        if (!layer.Rotation.EqualsApprox(walked.Rotation))
            walked.BaseRotation = layer.Rotation;

        var limb = pose.GetLimbOffset(walked.Part) / EyeManager.PixelsPerMeter;
        walked.Offset = pose.Tilt.RotateVec(walked.BaseOffset + limb) + pose.Body / EyeManager.PixelsPerMeter;
        walked.Rotation = walked.BaseRotation + pose.Tilt;
        _sprite.LayerSetOffset(layer, walked.Offset);
        _sprite.LayerSetRotation(layer, walked.Rotation);
    }

    private void UpdateShader(SpriteComponent sprite, int index, WalkLayer walked, WalkPose pose, int legTop, bool changed)
    {
        // A shader of its own costs every layer a draw call, so it only stays on while a limb is off its place.
        if (!pose.Splits(walked.Part))
        {
            RestoreShader(sprite, index, walked);
            return;
        }

        if (!walked.HasWalkShader)
        {
            if (!TryAttachShader(sprite, index, walked, legTop))
                return;

            changed = true;
        }

        if (!changed || walked.Shader is not { } shader)
            return;

        shader.SetParameter("side", pose.Direction switch
        {
            RsiDirection.East => 1f,
            RsiDirection.West => -1f,
            _ => 0f,
        });
        shader.SetParameter("arm_a", pose.ArmA);
        shader.SetParameter("arm_b", pose.ArmB);
        shader.SetParameter("leg_a", pose.LegA);
        shader.SetParameter("leg_b", pose.LegB);
    }

    private bool TryAttachShader(SpriteComponent sprite, int index, WalkLayer walked, int legTop)
    {
        var layer = walked.Layer;
        if (layer.Blank || layer.CopyToShaderParameters != null)
            return false;

        var prototype = layer.ShaderPrototype;
        var displaced = prototype == Displaced || prototype == DisplacementMapSystem.DisplacedUnshaded;
        var unshaded = prototype == SpriteSystem.UnshadedId || prototype == DisplacementMapSystem.DisplacedUnshaded;

        // The walk shader can't stand in for any other one, such a layer stays still.
        if (!displaced && !unshaded && prototype != Shaded && layer.Shader != null)
            return false;

        walked.BaseShader = layer.Shader;
        walked.BaseShaderPrototype = prototype;
        walked.Shader ??= _shaders.TryPop(out var used) ? used : _proto.Index(WalkShader).InstanceUnique();
        walked.Shader.SetParameter("part", (float) (walked.Part - WalkPart.Torso));
        walked.Shader.SetParameter("leg_top", (float) legTop);
        walked.Shader.SetParameter("size", (Vector2) layer.PixelSize);
        walked.Shader.SetParameter("displaced", displaced);
        walked.Shader.SetParameter("unshaded", unshaded);

        // The engine drops the shader of a layer whose prototype is "unshaded".
        sprite.LayerSetShader(index, walked.Shader, displaced ? prototype?.Id : null);
        return true;
    }

    private static void RestoreShader(SpriteComponent sprite, int index, WalkLayer walked)
    {
        if (!walked.HasWalkShader)
            return;

        if (walked.BaseShaderPrototype == SpriteSystem.UnshadedId)
            sprite.LayerSetShader(index, SpriteSystem.UnshadedId.Id);
        else
            sprite.LayerSetShader(index, walked.BaseShader, walked.BaseShaderPrototype?.Id);
    }

    private void ReturnShader(WalkLayer walked)
    {
        if (walked.Shader is { } shader)
            _shaders.Push(shader);
    }

    private void Deactivate(Entity<WalkAnimationStateComponent> ent)
    {
        if (!ent.Comp.Active)
            return;

        if (_spriteQuery.TryComp(ent, out var sprite))
            RestoreLayers(sprite, ent.Comp.Layers);

        foreach (var walked in ent.Comp.Layers)
        {
            ReturnShader(walked);
        }

        ent.Comp.Layers.Clear();
        ent.Comp.Steps = MathF.Round(ent.Comp.Steps) % 2;
        ent.Comp.StepRate = 0f;
        ent.Comp.Speed = 0f;
    }

    private void RestoreLayers(SpriteComponent sprite, List<WalkLayer> layers)
    {
        var borrowed = layers.ToDictionary(walked => walked.Layer);
        for (var i = 0; i < sprite.LayerData.Count; i++)
        {
            var layer = sprite.LayerData[i];
            if (!borrowed.TryGetValue(layer, out var walked))
                continue;

            if (layer.Offset.EqualsApprox(walked.Offset))
                _sprite.LayerSetOffset(layer, walked.BaseOffset);
            if (layer.Rotation.EqualsApprox(walked.Rotation))
                _sprite.LayerSetRotation(layer, walked.BaseRotation);

            RestoreShader(sprite, i, walked);
        }
    }
}
