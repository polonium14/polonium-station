using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Which cargo products the crew can order with their own money from NanoBank.
/// Everything on the listed markets is available unless it is excluded, so new products appear on their own.
/// </summary>
[Prototype]
public sealed partial class PrivateOrderCatalogPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Cargo markets whose products can be ordered. Salvage job rewards are on markets of their own.
    /// </summary>
    [DataField]
    public List<ProtoId<CargoMarketPrototype>> Markets = new() { "market" };

    /// <summary>
    /// Product categories (their localization keys) that stay department-only, such as weapons.
    /// </summary>
    [DataField]
    public List<string> ExcludedCategories = new();

    /// <summary>
    /// Single products that stay department-only.
    /// </summary>
    [DataField]
    public List<ProtoId<CargoProductPrototype>> ExcludedProducts = new();
}
