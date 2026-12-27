namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Raised on the mutations of a mob when somebody tries to get into its mind using their own mutation.
/// </summary>
[ByRefEvent]
public record struct MentalMutationAttemptEvent(EntityUid User, bool Cancelled = false);
