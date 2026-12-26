using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Restaurant;

[Serializable, NetSerializable]
public enum RestaurantTerminalUiKey : byte
{
    Key,
}

/// <summary>
/// What a guest is doing right now.
/// </summary>
[Serializable, NetSerializable]
public enum RestaurantCustomerStatus : byte
{
    /// <summary>
    /// Waits for a free seat.
    /// </summary>
    WaitingForSeat,

    /// <summary>
    /// Walks to its seat.
    /// </summary>
    GoingToSeat,

    /// <summary>
    /// Sits and waits for the order.
    /// </summary>
    WaitingForOrder,

    /// <summary>
    /// Fights someone who bothered it.
    /// </summary>
    Fighting,

    /// <summary>
    /// Walks back to the portal.
    /// </summary>
    Leaving,
}

/// <summary>
/// One guest on the terminal's list.
/// </summary>
/// <param name="Name">Name of the guest.</param>
/// <param name="Status">What the guest is doing.</param>
/// <param name="Order">What the guest ordered, null if it isn't waiting for anything.</param>
/// <param name="OrderItem">The ordered item, null for drinks.</param>
/// <param name="Patience">Patience left, from 0 to 1.</param>
[Serializable, NetSerializable]
public readonly record struct RestaurantTerminalGuest(
    string Name,
    RestaurantCustomerStatus Status,
    ProtoId<RestaurantOrderPrototype>? Order,
    EntProtoId? OrderItem,
    float Patience);

[Serializable, NetSerializable]
public sealed class RestaurantTerminalUiState(
    bool linked,
    bool powered,
    bool open,
    int served,
    int lost,
    int income,
    int freeSeats,
    int seats,
    List<RestaurantTerminalGuest> guests) : BoundUserInterfaceState
{
    /// <summary>
    /// Whether the terminal has a portal in range.
    /// </summary>
    public readonly bool Linked = linked;

    /// <summary>
    /// Whether that portal has power.
    /// </summary>
    public readonly bool Powered = powered;

    public readonly bool Open = open;
    public readonly int Served = served;
    public readonly int Lost = lost;
    public readonly int Income = income;
    public readonly int FreeSeats = freeSeats;
    public readonly int Seats = seats;
    public readonly List<RestaurantTerminalGuest> Guests = guests;
}

/// <summary>
/// Opens or closes the venue.
/// </summary>
[Serializable, NetSerializable]
public sealed class RestaurantTerminalSetOpenMessage(bool open) : BoundUserInterfaceMessage
{
    public readonly bool Open = open;
}

/// <summary>
/// Lays the free seats out again, after the tables or chairs were moved.
/// </summary>
[Serializable, NetSerializable]
public sealed class RestaurantTerminalArrangeSeatsMessage : BoundUserInterfaceMessage;
