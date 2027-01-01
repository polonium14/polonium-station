using Content.Shared.Chemistry.Components;

namespace Content.Shared._Polonium.Nutrition;

/// <summary>
/// Raised on an entity before every bite or sip to check whether it refuses what it is being given.
/// Whoever cancels this is responsible for telling <paramref name="User"/> why.
/// </summary>
/// <param name="User">Who is doing the feeding, may be the eater itself.</param>
/// <param name="Solution">The solution that would be consumed.</param>
[ByRefEvent]
public record struct ConsumeAttemptEvent(EntityUid User, Solution Solution, bool Cancelled = false);
