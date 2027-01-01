using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// A machine that sells extracts to the crew. Whoever has access to it stocks it and sets the prices.
/// </summary>
[RegisterComponent, Access(typeof(SlimeExtractVendorSystem))]
public sealed partial class SlimeExtractVendorComponent : Component
{
    public const string StockContainer = "slime_extract_stock";

    [DataField]
    public int MaxStock = 100;

    [DataField]
    public int MaxPrice = 5000;

    /// <summary>
    /// The department that gets the money.
    /// </summary>
    [DataField]
    public ProtoId<CargoAccountPrototype> Department = "Science";

    /// <summary>
    /// Prices set by hand. Any other extract costs what cargo would sell it for.
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, int> Prices = new();

    /// <summary>
    /// Spawned over the machine when it hands an extract over.
    /// </summary>
    [DataField]
    public EntProtoId SellEffect = "EffectSlimeExtractVendorSell";

    [DataField]
    public SoundSpecifier SellSound = new SoundPathSpecifier("/Audio/Machines/machine_vend.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Machines/custom_deny.ogg");
}
