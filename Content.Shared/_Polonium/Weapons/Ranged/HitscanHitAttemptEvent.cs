namespace Content.Shared._Polonium.Weapons.Ranged;

/// <summary>
/// Raised on an entity that a hitscan shot is about to hit.
/// Cancelled when the shot should miss it and fly on.
/// </summary>
[ByRefEvent]
public record struct HitscanHitAttemptEvent(bool Cancelled = false);
