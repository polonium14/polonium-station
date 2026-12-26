namespace Content.Shared._Polonium.Weapons.Melee;

/// <summary>
/// Raised on someone who swings a weapon. With <see cref="Miss"/> set the swing goes past everything.
/// </summary>
[ByRefEvent]
public record struct MeleeAimEvent(bool Miss = false);
