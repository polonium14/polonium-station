namespace Content.Server._Polonium.Economy;

/// <summary>
/// The cargo shuttle pays this fixed price for the item, whatever its reagents, materials or armor are worth.
/// For goods that paid vending machines sell for less than the calculated price, so buying them to sell
/// would earn money. Whatever is inside the item still counts on its own.
/// </summary>
[RegisterComponent]
public sealed partial class FixedCargoPriceComponent : Component
{
    /// <summary>
    /// Spesos cargo pays for the item itself, without its contents. Null turns an inherited fixed price off, for food
    /// that the chef also cooks.
    /// </summary>
    [DataField]
    public double? Price = 0;
}
