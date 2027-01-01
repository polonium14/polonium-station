using Content.Shared._Polonium.Restaurant;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Restaurant;

/// <summary>
/// The server side of a robot tourist's visit. Added together with <see cref="RestaurantCustomerComponent"/>
/// when the guest walks out of a portal.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(RestaurantSystem))]
public sealed partial class RestaurantVisitComponent : Component
{
    [ViewVariables]
    public EntityUid Portal;

    [ViewVariables]
    public ProtoId<RestaurantCustomerPrototype> Kind;

    [ViewVariables]
    public RestaurantCustomerStatus Status = RestaurantCustomerStatus.WaitingForSeat;

    /// <summary>
    /// The seat the guest took.
    /// </summary>
    [ViewVariables]
    public EntityUid? Seat;

    /// <summary>
    /// Seats the guest couldn't get to.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> BadSeats = new();

    /// <summary>
    /// Things already served that the guest didn't want, so it complains about each only once.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Refused = new();

    /// <summary>
    /// When the guest runs out of patience.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan PatienceEnd;

    /// <summary>
    /// When the guest gives up walking to its seat, or vanishes on its way out.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan WalkEnd;

    /// <summary>
    /// When the guest looks for a seat again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextSeatSearch;

    /// <summary>
    /// When the guest complains about waiting again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextComplaint;

    /// <summary>
    /// When being bothered counts again, so one burst of hits is one warning.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWarning;

    /// <summary>
    /// When the guest stops fighting.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan FightEnd;

    /// <summary>
    /// Whoever the guest is fighting.
    /// </summary>
    [ViewVariables]
    public EntityUid? FightTarget;
}
