namespace Content.Shared._Polonium.Weapons.Hitscan;

/// <summary>
/// Raised on everything a hitscan ray meets, to let it fly on as if the target was not there.
/// </summary>
[ByRefEvent]
public record struct HitscanPassAttemptEvent(EntityUid Shooter, bool Passes = false);
