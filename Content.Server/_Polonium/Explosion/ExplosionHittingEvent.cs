namespace Content.Server._Polonium.Explosion;

/// <summary>
/// Raised on an entity right before an explosion damages it, because the damage itself does not say where it came from.
/// </summary>
/// <param name="Cause">The entity that exploded. It may be gone already.</param>
[ByRefEvent]
public readonly record struct ExplosionHittingEvent(EntityUid? Cause);
