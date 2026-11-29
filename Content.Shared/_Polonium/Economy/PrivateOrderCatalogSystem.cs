using Content.Shared._Polonium.Cargo;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// The cargo products the crew can order with personal money, and their private prices.
/// Shared, so the PDA shows the same catalog and prices that the server charges.
/// </summary>
public sealed partial class PrivateOrderCatalogSystem : EntitySystem
{
    [Dependency] private CargoPriceMultiplierSystem _priceMultiplier = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private static readonly ProtoId<PrivateOrderCatalogPrototype> Catalog = "PrivateOrders";

    /// <summary>
    /// Private prices are rounded to this many spesos.
    /// </summary>
    private const int PriceStep = 10;

    /// <summary>
    /// Longest reason a buyer can write on the order. The cargo console has no limit, but this one comes from a PDA.
    /// </summary>
    public const int MaxReasonLength = 100;

    private float _markup;
    private readonly List<CargoProductPrototype> _products = new();
    private readonly HashSet<ProtoId<CargoProductPrototype>> _available = new();

    /// <summary>
    /// Every product that can be ordered privately.
    /// </summary>
    public IReadOnlyList<CargoProductPrototype> Products => _products;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.EconomyPrivateOrderMarkup, value => _markup = Math.Max(0f, value), true);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        LoadCatalog();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<CargoProductPrototype>() || args.WasModified<PrivateOrderCatalogPrototype>())
            LoadCatalog();
    }

    private void LoadCatalog()
    {
        _products.Clear();
        _available.Clear();

        if (!_proto.TryIndex(Catalog, out var catalog))
        {
            Log.Error($"Private order catalog {Catalog} is missing, nothing can be ordered privately.");
            return;
        }

        foreach (var product in _proto.EnumeratePrototypes<CargoProductPrototype>())
        {
            if (product.Abstract
                || !catalog.Markets.Contains(product.Group)
                || catalog.ExcludedCategories.Contains(product.Category)
                || catalog.ExcludedProducts.Contains(product.ID))
                continue;

            _products.Add(product);
            _available.Add(product.ID);
        }
    }

    /// <summary>
    /// Whether the product can be ordered with personal money.
    /// </summary>
    public bool IsAvailable(ProtoId<CargoProductPrototype> product)
    {
        return _available.Contains(product);
    }

    /// <summary>
    /// What a private order of one unit costs on the station: the department cost with this round's
    /// multiplier, plus the markup, rounded to <see cref="PriceStep"/>.
    /// </summary>
    public int GetPrice(EntityUid? station, CargoProductPrototype product)
    {
        var cost = _priceMultiplier.GetBuyCost(station, product) * (1 + _markup);
        return (int) Math.Round(cost / PriceStep, MidpointRounding.AwayFromZero) * PriceStep;
    }
}
