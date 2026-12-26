using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Restaurant;

/// <summary>
/// A thing robot tourists order and what they pay for it. Exactly one of <see cref="Item"/>,
/// <see cref="Reagent"/> and <see cref="OpenerSlots"/> is set.
/// </summary>
[Prototype]
public sealed partial class RestaurantOrderPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Spesos the guest leaves for the order.
    /// </summary>
    [DataField(required: true)]
    public int Price;

    /// <summary>
    /// The ordered dish or item.
    /// </summary>
    [DataField]
    public EntProtoId? Item;

    /// <summary>
    /// The ordered drink.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype>? Reagent;

    /// <summary>
    /// The guest wants a piece of clothing like the one worn by whoever opened the venue.
    /// Inventory slots it is picked from, with weights.
    /// </summary>
    [DataField]
    public Dictionary<string, float>? OpenerSlots;
}
