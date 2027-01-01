namespace Content.Shared._Polonium.Weapons.Ranged;

/// <summary>
/// Raised on the server on the mob that a client claims to have hit with a predicted projectile.
/// Cancelled when the projectile should have missed.
/// </summary>
[ByRefEvent]
public record struct PredictedHitAttemptEvent(EntityUid Projectile, bool Cancelled = false);
