namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// PDA program for Security: issues fines and lists the unpaid ones. It works only while the ID card
/// in the PDA passes the program's access reader.
/// </summary>
[RegisterComponent, Access(typeof(FinesCartridgeSystem))]
public sealed partial class FinesCartridgeComponent : Component
{
    /// <summary>
    /// Account number last looked up for a fine.
    /// </summary>
    [ViewVariables]
    public int? LookupNumber;

    /// <summary>
    /// Why the last action failed, shown in the program until the next action.
    /// </summary>
    [ViewVariables]
    public LocId? Error;
}
