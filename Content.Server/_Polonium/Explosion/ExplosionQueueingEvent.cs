namespace Content.Server._Polonium.Explosion;

/// <summary>
/// Raised broadcast before an entity's explosion is queued and logged. Handlers may lower <see cref="TotalIntensity"/> to absorb part of it.
/// </summary>
[ByRefEvent]
public record struct ExplosionQueueingEvent(EntityUid Cause, float TotalIntensity);
