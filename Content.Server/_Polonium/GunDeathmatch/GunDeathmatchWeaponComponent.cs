namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// A weapon, magazine or knife handed out by the match. Only the fighter it was given to can hold it.
/// </summary>
[RegisterComponent, UnsavedComponent]
[Access(typeof(GunDeathmatchSystem))]
public sealed partial class GunDeathmatchWeaponComponent : Component
{
    [DataField]
    public EntityUid? Fighter;

    /// <summary>
    /// Whether its melee hits count as the knife.
    /// </summary>
    [DataField]
    public bool Knife;

    /// <summary>
    /// Handed out to be thrown, so the hand gets another one once it leaves.
    /// </summary>
    [DataField]
    public bool Thrown;
}
