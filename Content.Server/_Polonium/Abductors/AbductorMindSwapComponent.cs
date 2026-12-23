namespace Content.Server._Polonium.Abductors;

/// <summary>
/// A body whose mind has been swapped with another specimen's for a while.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AbductorMindSwapSystem))]
public sealed partial class AbductorMindSwapComponent : Component
{
    [ViewVariables]
    public EntityUid Partner;

    /// <summary>
    /// The mind that belongs in this body and comes back to it when the swap runs out.
    /// </summary>
    [ViewVariables]
    public EntityUid OwnMind;

    [ViewVariables]
    public EntityUid? Ship;

    [ViewVariables, AutoPausedField]
    public TimeSpan EndsAt;
}
