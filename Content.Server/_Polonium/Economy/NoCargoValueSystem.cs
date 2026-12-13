using Content.Shared.Cargo;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Prices items with <see cref="NoCargoValueComponent"/> at zero, both when they are sold and when cargo estimates them
/// (vending machine stock, restock boxes).
/// </summary>
public sealed partial class NoCargoValueSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NoCargoValueComponent, PriceCalculationEvent>(OnPriceCalculation);
        SubscribeLocalEvent<EstimatedPriceCalculationEvent>(OnEstimatedPriceCalculation);
    }

    private void OnPriceCalculation(Entity<NoCargoValueComponent> ent, ref PriceCalculationEvent args)
    {
        args.Price = 0;
        args.Handled = true;
    }

    private void OnEstimatedPriceCalculation(ref EstimatedPriceCalculationEvent args)
    {
        if (args.Handled || !args.Prototype.HasComp<NoCargoValueComponent>(EntityManager.ComponentFactory))
            return;

        args.Price = 0;
        args.Handled = true;
    }
}
