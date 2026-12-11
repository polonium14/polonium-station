namespace Content.Shared._Polonium.Body;

/// <summary>
/// Raised on a changeling leaving regenerative stasis, after its damage and blood are healed and before it revives.
/// </summary>
[ByRefEvent]
public record struct RegenerativeStasisExitEvent;
