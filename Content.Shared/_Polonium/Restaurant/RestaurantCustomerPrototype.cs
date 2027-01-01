using Content.Shared.Dataset;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Restaurant;

/// <summary>
/// A kind of robot tourist: what it orders and what it says.
/// </summary>
[Prototype]
public sealed partial class RestaurantCustomerPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The mob that walks out of the portal.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// First parts of the robot's name.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> Names;

    /// <summary>
    /// What the guest orders in each kind of venue, with weights. The guest never visits a venue that isn't listed.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<RestaurantVenuePrototype>, Dictionary<ProtoId<RestaurantOrderPrototype>, float>> Orders = new();

    /// <summary>
    /// How long the guest waits for a seat and the order before leaving.
    /// </summary>
    [DataField]
    public TimeSpan Patience = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Whether the guest visits each kind of venue on the station at most once.
    /// </summary>
    [DataField]
    public bool Unique;

    /// <summary>
    /// Said on finding a seat.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> FoundSeatLines;

    /// <summary>
    /// Said when there is nowhere to sit.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> NoSeatLines;

    /// <summary>
    /// Said from time to time while waiting for the order.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> WaitingLines;

    /// <summary>
    /// Said on leaving with the order served.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> HappyLines;

    /// <summary>
    /// Said on leaving without the order.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> MadLines;

    /// <summary>
    /// Said when served something else than ordered.
    /// </summary>
    [DataField(required: true)]
    public LocId WrongItemLine;

    /// <summary>
    /// Said when the staff pulls the guest.
    /// </summary>
    [DataField(required: true)]
    public LocId FriendlyPullLine;

    /// <summary>
    /// Said to whoever attacks or drags the guest for the first time.
    /// </summary>
    [DataField(required: true)]
    public LocId FirstWarningLine;

    /// <summary>
    /// Said to whoever does it again.
    /// </summary>
    [DataField(required: true)]
    public LocId SecondWarningLine;

    /// <summary>
    /// Said when the guest starts to fight back.
    /// </summary>
    [DataField(required: true)]
    public LocId SelfDefenseLine;
}
