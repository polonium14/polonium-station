using Content.Server.Cargo.Systems;
using Content.Shared.Cargo;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Prices items with <see cref="FixedCargoPriceComponent"/> at their fixed price, both when they are sold and
/// when cargo estimates them (vending machine stock, restock boxes).
/// </summary>
public sealed partial class FixedCargoPriceSystem : EntitySystem
{
    [Dependency] private PricingSystem _pricing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FixedCargoPriceComponent, PriceCalculationEvent>(OnPriceCalculation);
        SubscribeLocalEvent<EstimatedPriceCalculationEvent>(OnEstimatedPriceCalculation);
    }

    private void OnPriceCalculation(Entity<FixedCargoPriceComponent> ent, ref PriceCalculationEvent args)
    {
        if (ent.Comp.Price is not { } price)
            return;

        if (TryComp<ContainerManagerComponent>(ent, out var containers))
        {
            foreach (var container in containers.Containers.Values)
            {
                foreach (var contained in container.ContainedEntities)
                    price += _pricing.GetPrice(contained);
            }
        }

        args.Price = price;
        args.Handled = true;
    }

    private void OnEstimatedPriceCalculation(ref EstimatedPriceCalculationEvent args)
    {
        if (args.Handled
            || !args.Prototype.TryGetComponent<FixedCargoPriceComponent>(out var fixedPrice, EntityManager.ComponentFactory)
            || fixedPrice.Price is not { } price)
            return;

        args.Price = price;
        args.Handled = true;
    }
}
