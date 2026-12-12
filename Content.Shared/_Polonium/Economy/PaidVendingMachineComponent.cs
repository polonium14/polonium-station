using Content.Shared.Cargo.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Makes a vending machine charge for every item that has a price in a <see cref="VendingPriceTierPrototype"/>.
/// The buyer pays either with cash put into the machine or with an ID card tapped on it; the last of the two
/// the buyer used decides. Items without a price stay free. Items the machine throws out on its own (wires, EMP)
/// are free too.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(SharedPaidVendingSystem))]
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

    /// <summary>
    /// Who tapped an ID card on the machine to pay with it. Cleared when they close the machine's window
    /// or put cash in. Anyone else at the machine pays with the cash inside it.
    /// </summary>
    [AutoNetworkedField]
    public EntityUid? CardUser;

    /// <summary>
    /// The card <see cref="CardUser"/> tapped, which pays as long as they still carry it.
    /// </summary>
    [AutoNetworkedField]
    public EntityUid? Card;
}
