using System.Numerics;
using Robust.Shared.Graphics.RSI;

namespace Content.Client._Polonium.WalkAnimation;

/// <summary>
/// Offsets in sprite pixels, y up. Limb A is the one on the left of the screen,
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
    public readonly Vector2 GetLimbOffset(WalkPart part)
    {
        var rightIsA = Direction is RsiDirection.South or RsiDirection.East;
        return part switch
        {
            WalkPart.RightArm => rightIsA ? ArmA : ArmB,
            WalkPart.LeftArm => rightIsA ? ArmB : ArmA,
            WalkPart.RightLeg => rightIsA ? LegA : LegB,
            WalkPart.LeftLeg => rightIsA ? LegB : LegA,
            _ => Vector2.Zero,
        };
    }

    /// <summary>
    /// Whether a layer with both sides in one picture has to be split by the shader.
    /// </summary>
    public readonly bool Splits(WalkPart part)
    {
        var arms = ArmA != Vector2.Zero || ArmB != Vector2.Zero;
        var legs = LegA != Vector2.Zero || LegB != Vector2.Zero;
        return part switch
        {
            WalkPart.Torso => arms || legs,
            WalkPart.Gloves => arms,
            WalkPart.Shoes => legs,
            _ => false,
        };
    }
}
