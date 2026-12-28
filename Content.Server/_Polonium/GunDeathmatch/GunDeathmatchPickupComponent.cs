using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Floats on the arena until a living fighter with the slot free touches it, and puts the clothing on them.
/// </summary>
[RegisterComponent, Access(typeof(GunDeathmatchSystem))]
public sealed partial class GunDeathmatchPickupComponent : Component
{
    /// <summary>
    /// What the fighter gets.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Clothing;

    /// <summary>
    /// Inventory slot it goes to.
    /// </summary>
    [DataField(required: true)]
    public string Slot;
}
