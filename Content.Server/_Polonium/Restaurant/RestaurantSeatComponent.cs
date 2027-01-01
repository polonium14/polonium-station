namespace Content.Server._Polonium.Restaurant;

/// <summary>
/// A marked seat for a robot tourist.
/// </summary>
[RegisterComponent, Access(typeof(RestaurantSystem))]
public sealed partial class RestaurantSeatComponent : Component
{
    [ViewVariables]
    public EntityUid Portal;

    /// <summary>
    /// The chair on the seat, null if the guest stands.
    /// </summary>
    [ViewVariables]
    public EntityUid? Chair;

    /// <summary>
    /// The guest who took the seat.
    /// </summary>
    [ViewVariables]
    public EntityUid? Guest;

    /// <summary>
    /// The tile in front of the seat where the order is served.
    /// </summary>
    [ViewVariables]
    public Vector2i TableTile;

    /// <summary>
    /// Whether there was a table on <see cref="TableTile"/>. The seat is given up when the table is gone.
    /// </summary>
    [ViewVariables]
    public bool HasTable;
}
