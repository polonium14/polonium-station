namespace Content.Server._Polonium.Body;

/// <summary>
/// Gives an organ a sale price if a player was ever in the crew species body it was born with. Printed organs and the organs of
/// animals, patient intake patients and other bodies nobody played sell for nothing, so none of them prints money.
/// </summary>
[RegisterComponent]
[Access(typeof(OrganPriceSystem))]
public sealed partial class OrganPriceComponent : Component
{
    /// <summary>
    /// What the organ is worth outside a body once it counts as harvested, at full integrity.
    /// With <see cref="MaxPrice"/> set, this is the lower bound of the roll and gets replaced by the rolled price.
    /// </summary>
    [DataField(required: true)]
    public double Price;

    /// <summary>
    /// If set, the price is rolled once between <see cref="Price"/> and this when the organ becomes harvested.
    /// </summary>
    [DataField]
    public double? MaxPrice;

    /// <summary>
    /// Whether a player has been in the body this organ was born with.
    /// </summary>
    [DataField]
    public bool Harvested;
}
