using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Xenobiology;

[Serializable, NetSerializable]
public enum SlimeExtractVendorUiKey : byte
{
    Key,
}

/// <summary>
/// One kind of extract on sale.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct SlimeExtractOffer(EntProtoId Extract, int Amount, int Price);

[Serializable, NetSerializable]
public sealed class SlimeExtractVendorState(List<SlimeExtractOffer> offers, int maxPrice) : BoundUserInterfaceState
{
    public readonly List<SlimeExtractOffer> Offers = offers;
    public readonly int MaxPrice = maxPrice;
}

/// <summary>
/// Buys one extract for the price that the buyer saw.
/// </summary>
[Serializable, NetSerializable]
public sealed class SlimeExtractVendorBuyMessage(EntProtoId extract, int price) : BoundUserInterfaceMessage
{
    public readonly EntProtoId Extract = extract;
    public readonly int Price = price;
}

/// <summary>
/// Takes one extract back out without paying.
/// </summary>
[Serializable, NetSerializable]
public sealed class SlimeExtractVendorTakeMessage(EntProtoId extract) : BoundUserInterfaceMessage
{
    public readonly EntProtoId Extract = extract;
}

[Serializable, NetSerializable]
public sealed class SlimeExtractVendorSetPriceMessage(EntProtoId extract, int price) : BoundUserInterfaceMessage
{
    public readonly EntProtoId Extract = extract;
    public readonly int Price = price;
}
