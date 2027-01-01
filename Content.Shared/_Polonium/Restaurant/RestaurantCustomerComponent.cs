using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Restaurant;

/// <summary>
/// A robot tourist visiting a venue. The networked part is what the client shows above its head.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), Access(typeof(SharedRestaurantSystem))]
public sealed partial class RestaurantCustomerComponent : Component
{
    /// <summary>
    /// The portal the guest came from. Its access decides who is the staff.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Portal;

    /// <summary>
    /// What the guest is waiting for, null before it orders and after it is served.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public ProtoId<RestaurantOrderPrototype>? Order;

    /// <summary>
    /// The item the guest wants, when it ordered an item and not a drink.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public EntProtoId? OrderItem;
}

[Serializable, NetSerializable]
public enum RestaurantCustomerVisuals : byte
{
    /// <summary>
    /// Whether the guest is on its way out.
    /// </summary>
    Leaving,
}

public enum RestaurantCustomerVisualLayers : byte
{
    /// <summary>
    /// The thought bubble behind the order.
    /// </summary>
    Bubble,

    /// <summary>
    /// The ordered item or the glass of the ordered drink.
    /// </summary>
    Order,

    /// <summary>
    /// The liquid in the glass.
    /// </summary>
    OrderFill,
}

[Serializable, NetSerializable]
public enum RestaurantPortalVisuals : byte
{
    /// <summary>
    /// Whether the venue is open.
    /// </summary>
    Open,
}
