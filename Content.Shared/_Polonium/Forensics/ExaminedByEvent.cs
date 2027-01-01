namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Raised on someone who took a close look at another entity.
/// </summary>
[ByRefEvent]
public readonly record struct TookALookEvent(EntityUid Target);
