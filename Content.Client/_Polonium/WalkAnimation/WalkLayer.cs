using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.WalkAnimation;

/// <summary>
/// What a sprite layer shows, which decides how it moves.
/// </summary>
public enum WalkPart : byte
{
    None,
    Still,
    RightArm,
    LeftArm,
    RightLeg,
    LeftLeg,

    // These show both sides in one picture, so a shader has to split them.
    Torso,
    Gloves,
    Shoes,
}

/// <summary>
/// A sprite layer changed by the animation: its own values, and the ones the animation gave it.
/// </summary>
public sealed class WalkLayer(SpriteComponent.Layer layer, WalkPart part)
{
    public readonly SpriteComponent.Layer Layer = layer;
    public readonly WalkPart Part = part;

    public Vector2 BaseOffset = layer.Offset;
    public Vector2 Offset = layer.Offset;
    public Angle BaseRotation = layer.Rotation;
    public Angle Rotation = layer.Rotation;

    public ShaderInstance? BaseShader;
    public ProtoId<ShaderPrototype>? BaseShaderPrototype;
    public ShaderInstance? Shader;

    public bool HasWalkShader => Shader != null && Layer.Shader == Shader;
}
