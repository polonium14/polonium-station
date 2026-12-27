namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// A place in a base where the members of one team appear.
/// </summary>
[RegisterComponent, Access(typeof(GunDeathmatchSystem))]
public sealed partial class GunDeathmatchBasePointComponent : Component
{
    /// <summary>
    /// Number of the base, from 0. The teams draw them before the match.
    /// </summary>
    [DataField(required: true)]
    public int Base;
}
