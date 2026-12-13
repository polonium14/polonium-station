namespace Content.Server._Polonium.Economy;

/// <summary>
/// The cargo shuttle pays nothing for this item, whatever its reagents or materials are worth.
/// For food that only comes from paid vending machines: its nutriment is worth more on the pallet than
/// the machine charges for it, so buying it, or throwing it out of a restocked machine, and selling it would earn money.
/// </summary>
[RegisterComponent]
public sealed partial class NoCargoValueComponent : Component
{
}
