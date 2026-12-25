using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.WalkAnimation;

/// <summary>
/// Client-side state of a <see cref="Content.Shared._Polonium.WalkAnimation.WalkAnimationComponent"/> entity.
/// </summary>
[RegisterComponent, Access(typeof(WalkAnimationSystem))]
public sealed partial class WalkAnimationStateComponent : Component
{
    /// <summary>
    /// Steps walked so far. The integer part picks which limbs swing, the fraction is how far into the step they are.
    /// </summary>
    [ViewVariables]
    public float Steps;

    [ViewVariables]
    public EntityUid LastParent;

    [ViewVariables]
    public Vector2 LastPosition;

    /// <summary>
    /// Seconds since the mob last moved.
    /// </summary>
    [ViewVariables]
    public float IdleTime;

    /// <summary>
    /// Whether the sprite layers are currently changed by the animation.
    /// </summary>
    [ViewVariables]
    public bool Active;

    [ViewVariables]
    public WalkPose Pose;

    public readonly Dictionary<SpriteComponent.Layer, WalkLayer> Layers = new();
}

public enum WalkGait : byte
{
    None,
    Crawl,
    Walk,
    Sprint,
    Hop,
}

/// <summary>
/// What a sprite layer shows, which decides how it moves.
/// </summary>
public enum WalkPart : byte
{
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
/// Offsets for one frame, in sprite pixels with y up. Limb A is the one on the left of the screen,
/// or the one nearer to the viewer when the mob is seen from the side.
/// </summary>
public record struct WalkPose(
    RsiDirection Direction,
    Vector2 ArmA,
    Vector2 ArmB,
    Vector2 LegA,
    Vector2 LegB,
    Vector2 Body,
    Angle Tilt)
{
    public readonly bool LimbsMove =>
        ArmA != Vector2.Zero || ArmB != Vector2.Zero || LegA != Vector2.Zero || LegB != Vector2.Zero;
}

/// <summary>
/// The original values of a sprite layer changed by the animation, and the values the animation gave it.
/// </summary>
public sealed class WalkLayer
{
    public Vector2 BaseOffset;
    public Vector2 Offset;
    public Angle BaseRotation;
    public Angle Rotation;

    public ShaderInstance? BaseShader;
    public ProtoId<ShaderPrototype>? BaseShaderPrototype;
    public ShaderInstance? Shader;

    public bool Seen;
}
