namespace Content.Shared._Polonium.Interaction;

/// <summary>
/// Raised on someone who is about to use the suicide command.
/// </summary>
[ByRefEvent]
public record struct SuicideAttemptEvent(bool Cancelled = false);
