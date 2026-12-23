using Robust.Shared.Map;

namespace Content.Server._Polonium.Abductors;

/// <summary>
/// Raised on an abductor ship and broadcast after a specimen has been entered into its register.
/// </summary>
[ByRefEvent]
public readonly record struct AbductorExperimentRecordedEvent(EntityUid Ship, EntityUid Subject, bool Clean);

/// <summary>
/// Raised on an abductor ship and broadcast after a gland has answered a pulse from the observation console.
/// </summary>
/// <param name="Where">Where the specimen stood when the pulse hit, before the gland could move it.</param>
[ByRefEvent]
public readonly record struct AbductorGlandPulsedEvent(EntityUid Ship, EntityUid Specimen, EntityUid User, EntityCoordinates Where);

/// <summary>
/// Raised on an abductor ship and broadcast after two specimens have left it in each other's bodies.
/// </summary>
[ByRefEvent]
public readonly record struct AbductorMindsSwappedEvent(EntityUid Ship, EntityUid First, EntityUid Second);

/// <summary>
/// Broadcast when a mind swap has run out. <paramref name="Intact"/> is false if either body did not live through it.
/// </summary>
[ByRefEvent]
public readonly record struct AbductorMindSwapEndedEvent(EntityUid? Ship, bool Intact);

/// <summary>
/// Raised on an abductor ship and broadcast after its crew has confirmed a hypothesis.
/// </summary>
[ByRefEvent]
public readonly record struct AbductorHypothesisConfirmedEvent(EntityUid Ship);

/// <summary>
/// Raised on an abductor ship and broadcast after the resonance its drive started has run to the end.
/// </summary>
[ByRefEvent]
public readonly record struct AbductorResonanceCompletedEvent(EntityUid Ship);
