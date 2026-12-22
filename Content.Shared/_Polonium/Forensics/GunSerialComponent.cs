using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// A firearm with a serial number stamped on its frame. The number links it to an entry in the gun registry until
/// someone files it off.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GunSerialComponent : Component
{
    /// <summary>
    /// The number, generated when the gun is made.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Serial = string.Empty;

    /// <summary>
    /// Whether the number was filed off. The scanner cannot read it then.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Filed;

    /// <summary>
    /// How long filing the number off takes.
    /// </summary>
    [DataField]
    public TimeSpan FileDelay = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Whether the gun came out of the station's armory and waits for the first person to pick it up.
    /// </summary>
    [DataField]
    public bool FromArmory;
}
