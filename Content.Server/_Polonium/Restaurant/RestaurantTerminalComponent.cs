using Content.Shared._Polonium.Restaurant;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Restaurant;

/// <summary>
/// Opens, closes and shows a venue. Works with the nearest portal of the same kind of venue on its grid.
/// </summary>
[RegisterComponent, Access(typeof(RestaurantSystem))]
public sealed partial class RestaurantTerminalComponent : Component
{
    [DataField(required: true)]
    public ProtoId<RestaurantVenuePrototype> Venue;

    /// <summary>
    /// How many tiles away the portal may be.
    /// </summary>
    [DataField]
    public float LinkRange = 15f;
}
