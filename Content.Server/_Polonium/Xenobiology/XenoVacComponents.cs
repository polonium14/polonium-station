using Robust.Shared.Audio;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// A nozzle that sucks slimes into the tank its user carries and spits them out again.
/// </summary>
[RegisterComponent, Access(typeof(XenoVacSystem))]
public sealed partial class XenoVacNozzleComponent : Component
{
    /// <summary>
    /// How long a slime cannot move after it was thrown out.
    /// </summary>
    [DataField]
    public TimeSpan ReleaseStun = TimeSpan.FromSeconds(2);

    [DataField]
    public SoundSpecifier SuctionSound = new SoundPathSpecifier("/Audio/Effects/zzzt.ogg");

    [DataField]
    public SoundSpecifier ReleaseSound = new SoundPathSpecifier("/Audio/Weapons/click.ogg");
}

/// <summary>
/// A tank for slimes, worn on the back.
/// </summary>
[RegisterComponent, Access(typeof(XenoVacSystem))]
public sealed partial class XenoVacTankComponent : Component
{
    public const string ContainerId = "xeno_vac_tank";

    [DataField]
    public int Capacity = 10;
}
