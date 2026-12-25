using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.WalkAnimation;

/// <summary>
/// A mob with <see cref="WalkAnimationComponent"/> hops along instead of walking. Changes only the looks, not the speed.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HopGaitComponent : Component
{
    /// <summary>
    /// Height of a hop in tiles.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Height = 0.25f;

    /// <summary>
    /// How far the body leans in the air, to the other side on every hop.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Angle Tilt = Angle.FromDegrees(12);
}
