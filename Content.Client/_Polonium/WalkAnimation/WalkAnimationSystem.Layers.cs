using System.Numerics;
using Content.Client.DisplacementMap;
using Content.Shared._Polonium.WalkAnimation;
using Content.Shared.DisplacementMap;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.WalkAnimation;

public sealed partial class WalkAnimationSystem
{
    private static readonly ProtoId<ShaderPrototype> Shader = "PoloniumWalkAnimation";
    private static readonly ProtoId<ShaderPrototype> Displaced = "DisplacedDraw";

    /// <summary>
    /// Clothing slots in the sprite. The layers between two slots or body parts belong to the first of them.
    /// </summary>
    private static readonly Dictionary<string, WalkPart> SlotParts = new()
    {
        { "jumpsuit", WalkPart.Torso },
        { "outerClothing", WalkPart.Torso },
        { "gloves", WalkPart.Gloves },
        { "shoes", WalkPart.Shoes },
        { "ears", WalkPart.Still },
        { "eyes", WalkPart.Still },
        { "belt", WalkPart.Still },
        { "id", WalkPart.Still },
        { "back", WalkPart.Still },
        { "neck", WalkPart.Still },
        { "suitstorage", WalkPart.Still },
        { "mask", WalkPart.Still },
        { "head", WalkPart.Still },
        { "pocket1", WalkPart.Still },
        { "pocket2", WalkPart.Still },
    };

    private readonly List<(Enum Key, WalkPart Part)> _bodyParts = new();
    private readonly List<WalkPart?> _parts = new();
    private readonly List<SpriteComponent.Layer> _gone = new();
    private readonly Stack<ShaderInstance> _shaders = new();

    private void InitializeLayers()
    {
        foreach (var layer in Enum.GetValues<HumanoidVisualLayers>())
        {
            _bodyParts.Add((layer, GetBodyPart(layer)));
        }
    }

    private static WalkPart GetBodyPart(HumanoidVisualLayers layer)
    {
        return layer switch
        {
            HumanoidVisualLayers.Chest => WalkPart.Torso,
            HumanoidVisualLayers.UndergarmentTop => WalkPart.Torso,
            HumanoidVisualLayers.UndergarmentBottom => WalkPart.Torso,
            HumanoidVisualLayers.RArm => WalkPart.RightArm,
            HumanoidVisualLayers.RHand => WalkPart.RightArm,
            HumanoidVisualLayers.LArm => WalkPart.LeftArm,
            HumanoidVisualLayers.LHand => WalkPart.LeftArm,
            HumanoidVisualLayers.RLeg => WalkPart.RightLeg,
            HumanoidVisualLayers.RFoot => WalkPart.RightLeg,
            HumanoidVisualLayers.LLeg => WalkPart.LeftLeg,
            HumanoidVisualLayers.LFoot => WalkPart.LeftLeg,
            _ => WalkPart.Still,
        };
    }

    /// <summary>
    /// Fills <see cref="_parts"/> with the part shown by every layer of the sprite.
    /// </summary>
    private void GetParts(Entity<SpriteComponent> sprite)
    {
        _parts.Clear();
        while (_sprite.LayerExists(sprite.AsNullable(), _parts.Count))
        {
            _parts.Add(null);
        }

        foreach (var (key, part) in _bodyParts)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var index, false))
                _parts[index] = part;
        }

        foreach (var (key, part) in SlotParts)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var index, false))
                _parts[index] = part;
        }

        var current = WalkPart.Still;
        for (var i = 0; i < _parts.Count; i++)
        {
            current = _parts[i] ?? current;
            _parts[i] = current;
        }

        if (!_handsQuery.TryComp(sprite, out var hands))
            return;

        SetHeldParts(sprite, hands, HandLocation.Right, WalkPart.RightArm);
        SetHeldParts(sprite, hands, HandLocation.Left, WalkPart.LeftArm);
    }

    private void SetHeldParts(Entity<SpriteComponent> sprite, HandsComponent hands, HandLocation location, WalkPart part)
    {
        IReadOnlyDictionary<HandLocation, HashSet<string>> revealed = hands.RevealedLayers;
        if (!revealed.TryGetValue(location, out var keys))
            return;

        foreach (var key in keys)
        {
            if (_sprite.LayerMapTryGet(sprite.AsNullable(), key, out var index, false))
                _parts[index] = part;
        }
    }

    private void UpdateLayers(Entity<WalkAnimationComponent, WalkAnimationStateComponent, SpriteComponent> ent, WalkPose pose)
    {
        var (uid, walk, state, sprite) = ent;
        var changed = pose != state.Pose;
        state.Pose = pose;

        GetParts((uid, sprite));
        for (var i = 0; i < _parts.Count; i++)
        {
            if (!_sprite.TryGetLayer((uid, sprite), i, out var layer, false))
                continue;

            if (!state.Layers.TryGetValue(layer, out var walked))
            {
                walked = new WalkLayer
                {
                    BaseOffset = layer.Offset,
                    Offset = layer.Offset,
                    BaseRotation = layer.Rotation,
                    Rotation = layer.Rotation,
                };
                state.Layers.Add(layer, walked);
            }

            walked.Seen = true;
            var part = _parts[i] ?? WalkPart.Still;
            MoveLayer(layer, walked, pose, GetLimbOffset(part, pose));

            if (part is WalkPart.Torso or WalkPart.Gloves or WalkPart.Shoes)
                UpdateShader(sprite, i, layer, walked, part, walk.LegTop, pose, changed);
        }

        foreach (var (layer, walked) in state.Layers)
        {
            if (!walked.Seen)
                _gone.Add(layer);

            walked.Seen = false;
        }

        foreach (var layer in _gone)
        {
            ReturnShader(state.Layers[layer]);
            state.Layers.Remove(layer);
        }

        _gone.Clear();
    }

    private static Vector2 GetLimbOffset(WalkPart part, WalkPose pose)
    {
        var rightIsA = pose.Direction is RsiDirection.South or RsiDirection.East;
        return part switch
        {
            WalkPart.RightArm => rightIsA ? pose.ArmA : pose.ArmB,
            WalkPart.LeftArm => rightIsA ? pose.ArmB : pose.ArmA,
            WalkPart.RightLeg => rightIsA ? pose.LegA : pose.LegB,
            WalkPart.LeftLeg => rightIsA ? pose.LegB : pose.LegA,
            _ => Vector2.Zero,
        };
    }

    private void MoveLayer(SpriteComponent.Layer layer, WalkLayer walked, WalkPose pose, Vector2 limb)
    {
        // Something else moved the layer in the meantime.
        if (!layer.Offset.EqualsApprox(walked.Offset))
            walked.BaseOffset = layer.Offset;
        if (!layer.Rotation.EqualsApprox(walked.Rotation))
            walked.BaseRotation = layer.Rotation;

        walked.Offset = pose.Tilt.RotateVec(walked.BaseOffset + limb / EyeManager.PixelsPerMeter)
                        + pose.Body / EyeManager.PixelsPerMeter;
        walked.Rotation = walked.BaseRotation + pose.Tilt;
        _sprite.LayerSetOffset(layer, walked.Offset);
        _sprite.LayerSetRotation(layer, walked.Rotation);
    }

    private void UpdateShader(
        SpriteComponent sprite,
        int index,
        SpriteComponent.Layer layer,
        WalkLayer walked,
        WalkPart part,
        int legTop,
        WalkPose pose,
        bool changed)
    {
        if (walked.Shader == null || layer.Shader != walked.Shader)
        {
            if (layer.Blank || !pose.LimbsMove || !TryGetShaderMode(layer, out var displaced, out var unshaded))
                return;

            walked.BaseShader = layer.Shader;
            walked.BaseShaderPrototype = layer.ShaderPrototype;
            walked.Shader ??= _shaders.TryPop(out var used) ? used : _proto.Index(Shader).InstanceUnique();
            walked.Shader.SetParameter("part", (float) (part - WalkPart.Torso));
            walked.Shader.SetParameter("leg_top", (float) legTop);
            walked.Shader.SetParameter("size", (Vector2) (layer.ActualRsi?.Size ?? layer.Texture!.Size));
            walked.Shader.SetParameter("displaced", displaced ? 1f : 0f);
            walked.Shader.SetParameter("unshaded", unshaded ? 1f : 0f);

            // The engine drops the shader of a layer whose prototype is "unshaded".
            sprite.LayerSetShader(index, walked.Shader, displaced ? layer.ShaderPrototype?.Id : null);
            changed = true;
        }

        if (!changed)
            return;

        walked.Shader.SetParameter("side", pose.Direction switch
        {
            RsiDirection.East => 1f,
            RsiDirection.West => -1f,
            _ => 0f,
        });
        walked.Shader.SetParameter("arm_a", pose.ArmA);
        walked.Shader.SetParameter("arm_b", pose.ArmB);
        walked.Shader.SetParameter("leg_a", pose.LegA);
        walked.Shader.SetParameter("leg_b", pose.LegB);
    }

    /// <summary>
    /// The walk shader takes over the shaders it knows. Layers with any other shader keep it and stay still.
    /// </summary>
    private static bool TryGetShaderMode(SpriteComponent.Layer layer, out bool displaced, out bool unshaded)
    {
        displaced = layer.ShaderPrototype == Displaced || layer.ShaderPrototype == DisplacementMapSystem.DisplacedUnshaded;
        unshaded = layer.ShaderPrototype == SpriteSystem.UnshadedId || layer.ShaderPrototype == DisplacementMapSystem.DisplacedUnshaded;
        return displaced || unshaded || layer.Shader == null;
    }

    private void Deactivate(Entity<WalkAnimationStateComponent> ent)
    {
        if (!ent.Comp.Active)
            return;

        ent.Comp.Active = false;
        ent.Comp.Pose = default;
        ent.Comp.Steps = MathF.Ceiling(ent.Comp.Steps) % 2;

        if (_spriteQuery.TryComp(ent, out var sprite))
        {
            for (var i = 0; _sprite.TryGetLayer((ent, sprite), i, out var layer, false); i++)
            {
                if (ent.Comp.Layers.TryGetValue(layer, out var walked))
                    RestoreLayer(sprite, i, layer, walked);
            }
        }

        foreach (var walked in ent.Comp.Layers.Values)
        {
            ReturnShader(walked);
        }

        ent.Comp.Layers.Clear();
    }

    private void RestoreLayer(SpriteComponent sprite, int index, SpriteComponent.Layer layer, WalkLayer walked)
    {
        if (layer.Offset.EqualsApprox(walked.Offset))
            _sprite.LayerSetOffset(layer, walked.BaseOffset);
        if (layer.Rotation.EqualsApprox(walked.Rotation))
            _sprite.LayerSetRotation(layer, walked.BaseRotation);

        if (walked.Shader == null || layer.Shader != walked.Shader)
            return;

        if (walked.BaseShaderPrototype == SpriteSystem.UnshadedId)
            sprite.LayerSetShader(index, SpriteSystem.UnshadedId.Id);
        else
            sprite.LayerSetShader(index, walked.BaseShader, walked.BaseShaderPrototype?.Id);
    }

    private void ReturnShader(WalkLayer walked)
    {
        if (walked.Shader != null)
            _shaders.Push(walked.Shader);

        walked.Shader = null;
    }
}
