using Content.Shared.Cargo.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Makes a vending machine charge the user's personal bank account for every item that has a price
/// in a <see cref="VendingPriceTierPrototype"/>. Items without a price stay free.
/// Items the machine throws out on its own (wires, EMP) are free too.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedPaidVendingSystem))]
public sealed partial class PaidVendingMachineComponent : Component
{
    /// <summary>
    /// Department account of the machine's station that receives the payment.
    /// </summary>
    [DataField]
    public ProtoId<CargoAccountPrototype> Account = "Service";

    /// <summary>
    /// Items that stay free in this machine even though they have a price elsewhere.
    /// </summary>
    [DataField]
    public HashSet<EntProtoId> FreeItems = new();

    /// <summary>
    /// Makes every item free. For a machine whose parent is paid but which itself hands out work equipment,
    /// such as the seed vendor locked to Hydroponics, because a child prototype can't remove a component.
    /// </summary>
    [DataField]
    public bool AllItemsFree;
}
