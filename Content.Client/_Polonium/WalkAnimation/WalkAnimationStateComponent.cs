using Robust.Shared.Map;

namespace Content.Client._Polonium.WalkAnimation;

[RegisterComponent, Access(typeof(WalkAnimationSystem))]
public sealed partial class WalkAnimationStateComponent : Component
{
    /// <summary>
    /// Steps walked so far. The integer part picks which limbs swing, the fraction is how far into the step they are.
    /// </summary>
    [ViewVariables]
    public float Steps;

    /// <summary>
    /// Steps per second of the current step.
    /// </summary>
    [ViewVariables]
    public float StepRate;

    [ViewVariables]
    public float Speed;

    /// <summary>
    /// Whether the mob has been moving by its own input since it last stood still.
    /// </summary>
    [ViewVariables]
    public bool Steered;

    [ViewVariables]
    public EntityCoordinates LastCoordinates;

    /// <summary>
    /// Seconds since the mob last moved.
    /// </summary>
    [ViewVariables]
    public float IdleTime;

    [ViewVariables]
    public WalkPose Pose;

    /// <summary>
    /// The sprite layers in their drawing order, borrowed for as long as the mob walks.
    /// </summary>
    public readonly List<WalkLayer> Layers = new();

    [ViewVariables]
    public bool Active => Layers.Count > 0;
}
