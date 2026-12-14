using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Prices items with <see cref="NoCargoValueComponent"/> at zero, both when they are sold and when cargo estimates them
/// (vending machine stock, restock boxes), and marks everything a paid vending machine hands out with it.
/// </summary>
public sealed partial class NoCargoValueSystem : EntitySystem
{
    [Dependency] private PricingSystem _pricing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NoCargoValueComponent, PriceCalculationEvent>(OnPriceCalculation);
        SubscribeLocalEvent<EstimatedPriceCalculationEvent>(OnEstimatedPriceCalculation);
        SubscribeLocalEvent<PaidVendingMachineComponent, VendingMachineItemSpawnedEvent>(OnItemSpawned);
    }

    private void OnPriceCalculation(Entity<NoCargoValueComponent> ent, ref PriceCalculationEvent args)
    {
        // The item itself is worth nothing, but whatever a player put into it later still counts.
        var price = 0.0;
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
        if (args.Handled || !args.Prototype.HasComp<NoCargoValueComponent>(EntityManager.ComponentFactory))
            return;

        args.Price = 0;
        args.Handled = true;
    }

    private void OnItemSpawned(Entity<PaidVendingMachineComponent> ent, ref VendingMachineItemSpawnedEvent args)
    {
        // Paid machines sell some goods below what cargo pays for them (meals with a toy, cigarette packs,
        // contraband food), and a wire throws stock out for free, so nothing they hand out sells on a pallet.
        MarkNoValue(args.Item);
    }

    private void MarkNoValue(EntityUid uid)
    {
        EnsureComp<NoCargoValueComponent>(uid);

        if (!TryComp<ContainerManagerComponent>(uid, out var containers))
            return;

        foreach (var container in containers.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
                MarkNoValue(contained);
        }
    }
}
