namespace Content.Server._Polonium.Meme;

/// <summary>
/// A game rule that brings a memetic anomaly into the round.
/// </summary>
[RegisterComponent, Access(typeof(MemeRuleSystem))]
public sealed partial class MemeRuleComponent : Component
{
    /// <summary>
    /// Minds that took the anomaly over from its first player, with the names for the summary of the round.
    /// </summary>
    [ViewVariables]
    public List<(EntityUid Mind, string Name)> Heirs = new();
}
