namespace Content.Server._Polonium.Abductors;

/// <summary>
/// Brings the abductor ship next to the station, greets its crew and keeps the facts
/// the Curator's verdict is written from at the end of the round.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AbductorRuleSystem))]
public sealed partial class AbductorRuleComponent : Component
{
    /// <summary>
    /// How often the ship is checked for uninvited guests.
    /// </summary>
    [DataField]
    public TimeSpan BoardingCheckInterval = TimeSpan.FromSeconds(5);

    [ViewVariables]
    public EntityUid? Ship;

    [ViewVariables]
    public readonly List<EntityUid> CrewMinds = new();

    [ViewVariables]
    public int Experiments;

    [ViewVariables]
    public int CleanExperiments;

    [ViewVariables]
    public int Pulses;

    [ViewVariables]
    public int Hypotheses;

    [ViewVariables]
    public int SwapsIntact;

    [ViewVariables]
    public int SwapsLost;

    /// <summary>
    /// Whether the ship has held a gland resonance to the end.
    /// </summary>
    [ViewVariables]
    public bool Resonance;

    /// <summary>
    /// Whether someone from the station has got aboard on their own.
    /// </summary>
    [ViewVariables]
    public bool Boarded;

    [ViewVariables, AutoPausedField]
    public TimeSpan NextBoardingCheck;
}
