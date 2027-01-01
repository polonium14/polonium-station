using Content.Shared._Polonium.Restaurant;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Restaurant;

/// <summary>
/// A portal robot tourists come from. It holds the whole state of its venue.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(RestaurantSystem))]
public sealed partial class RestaurantPortalComponent : Component
{
    /// <summary>
    /// The kind of venue the portal serves.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<RestaurantVenuePrototype> Venue;

    /// <summary>
    /// The mark laid out on the floor for each seat.
    /// </summary>
    [DataField]
    public EntProtoId SeatPrototype = "RestaurantSeat";

    /// <summary>
    /// What the guests pay with.
    /// </summary>
    [DataField]
    public ProtoId<StackPrototype> Currency = "Credit";

    /// <summary>
    /// How much of a dish has to be left for a guest to accept it, as a share of a fresh one.
    /// </summary>
    [DataField]
    public float MinFoodPortion = 0.75f;

    /// <summary>
    /// How many units of the ordered drink have to be in the glass.
    /// </summary>
    [DataField]
    public float MinDrinkVolume = 10f;

    /// <summary>
    /// How much of the glass the ordered drink has to be, from 0 to 1.
    /// </summary>
    [DataField]
    public float MinDrinkShare = 0.5f;

    [DataField]
    public SoundSpecifier ArriveSound = new SoundPathSpecifier("/Audio/Effects/teleport_arrival.ogg", AudioParams.Default.WithVolume(-6f));

    [DataField]
    public SoundSpecifier LeaveSound = new SoundPathSpecifier("/Audio/Effects/teleport_departure.ogg", AudioParams.Default.WithVolume(-6f));

    [DataField]
    public SoundSpecifier PaySound = new SoundPathSpecifier("/Audio/Effects/kaching.ogg", AudioParams.Default.WithVolume(-4f));

    /// <summary>
    /// Whether the venue takes guests.
    /// </summary>
    [ViewVariables]
    public bool Open;

    /// <summary>
    /// Whoever opened the venue last.
    /// </summary>
    [ViewVariables]
    public EntityUid? OpenedBy;

    /// <summary>
    /// When the next guest may come. Kept while closed, so reopening doesn't bring guests sooner.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextGuest;

    /// <summary>
    /// When the seats may be laid out again because a guest found none.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextArrange;

    /// <summary>
    /// When the terminal may open or close the venue again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextToggle;

    /// <summary>
    /// Guests who are in the venue now, also the leaving ones.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Guests = new();

    /// <summary>
    /// Marked seats.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Seats = new();

    /// <summary>
    /// Unique guests who already visited, also through the station's other portals of the kind.
    /// </summary>
    [ViewVariables]
    public HashSet<ProtoId<RestaurantCustomerPrototype>> UniqueSeen = new();

    /// <summary>
    /// How many times each troublemaker bothered the guests.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, int> Warnings = new();

    [ViewVariables]
    public int Served;

    [ViewVariables]
    public int Lost;

    [ViewVariables]
    public int Income;
}
