using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// A price group for paid vending machines: every listed item costs the same in every paid machine.
/// </summary>
[Prototype]
public sealed partial class VendingPriceTierPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Spesos the item costs.
    /// </summary>
    [DataField(required: true)]
    public int Price;

    /// <summary>
    /// Items sold at this price.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Items = new();
}
