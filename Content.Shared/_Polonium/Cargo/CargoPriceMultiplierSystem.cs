using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Shared._Polonium.Cargo;

/// <summary>
/// Applies the per-round cargo price multipliers from <see cref="CargoPriceMultiplierComponent"/>.
/// </summary>
public sealed partial class CargoPriceMultiplierSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CargoPriceMultiplierComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<CargoPriceMultiplierComponent> ent, ref MapInitEvent args)
    {
        // The CVars are server-only, the client gets the values from the networked component.
        if (_net.IsClient)
            return;

        // Negative multipliers would make orders give money or sales take it.
        ent.Comp.BuyMultiplier = Math.Max(0f, _cfg.GetCVar(CCVars.CargoBuyPriceMultiplier));
        ent.Comp.SellMultiplier = Math.Max(0f, _cfg.GetCVar(CCVars.CargoSellPriceMultiplier));

        // Every margin against reselling (cargo orders, private orders, paid vending machines) is checked on
        // base prices. Selling above base prices, or above what orders cost, would make buying to sell pay.
        var maxSell = Math.Min(1f, ent.Comp.BuyMultiplier);
        if (ent.Comp.SellMultiplier > maxSell)
        {
            Log.Warning($"cargo.sell_price_multiplier {ent.Comp.SellMultiplier} would let buying to sell make money, using {maxSell} instead.");
            ent.Comp.SellMultiplier = maxSell;
        }

        Dirty(ent);
    }

    /// <summary>
    /// Returns the cost of a single unit of the product on the given station.
    /// Without a station or multiplier the base cost is returned.
    /// </summary>
    public int GetBuyCost(EntityUid? station, CargoProductPrototype product)
    {
        if (!TryComp<CargoPriceMultiplierComponent>(station, out var multiplier))
            return product.Cost;

        return (int) Math.Round(product.Cost * multiplier.BuyMultiplier);
    }

    /// <summary>
    /// Returns how much the station receives for goods with the given base price.
    /// Without a station or multiplier the base price is returned.
    /// </summary>
    public double GetSellPrice(EntityUid? station, double price)
    {
        if (!TryComp<CargoPriceMultiplierComponent>(station, out var multiplier))
            return price;

        return price * multiplier.SellMultiplier;
    }
}
