using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Restaurant;

/// <summary>
/// A kind of venue that robot tourists visit, for example a restaurant or a bar.
/// </summary>
[Prototype]
public sealed partial class RestaurantVenuePrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Name of the venue shown to players.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Guests who may come and how often each kind is picked.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<RestaurantCustomerPrototype>, float> Customers = new();

    /// <summary>
    /// Shortest time between two guests.
    /// </summary>
    [DataField]
    public TimeSpan MinGuestDelay = TimeSpan.FromSeconds(80);

    /// <summary>
    /// Longest time between two guests.
    /// </summary>
    [DataField]
    public TimeSpan MaxGuestDelay = TimeSpan.FromSeconds(100);

    /// <summary>
    /// How soon after opening the first guest comes.
    /// </summary>
    [DataField]
    public TimeSpan FirstGuestDelay = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Most guests in the venue at once. There is also never more than one guest above the number of seats.
    /// </summary>
    [DataField]
    public int MaxGuests = 6;

    /// <summary>
    /// How many tiles from the portal the seats are laid out.
    /// </summary>
    [DataField]
    public int SeatRange = 7;

    /// <summary>
    /// Most seats laid out at once.
    /// </summary>
    [DataField]
    public int MaxSeats = 10;
}
