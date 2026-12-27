namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// A place on the arena where a vest can appear.
/// </summary>
[RegisterComponent, Access(typeof(GunDeathmatchSystem))]
public sealed partial class GunDeathmatchVestPointComponent : Component
{
    /// <summary>
    /// As far from one base as from the other. Only such places are fair to both teams.
    /// </summary>
    [DataField]
    public bool Middle;
}
