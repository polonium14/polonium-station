using Content.Shared.Atmos;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Changes the air around the target.
/// </summary>
public sealed partial class AdjustAir : EntityEffectBase<AdjustAir>
{
    /// <summary>
    /// How many tiles away the air still changes.
    /// </summary>
    [DataField]
    public int Radius = 1;

    /// <summary>
    /// The gas to take out of the air.
    /// </summary>
    [DataField]
    public Gas? Remove;

    /// <summary>
    /// What the removed gas turns into.
    /// </summary>
    [DataField]
    public EntProtoId? Product;

    /// <summary>
    /// How much gas goes into one <see cref="Product"/>. Without this much on a tile nothing is taken.
    /// </summary>
    [DataField]
    public float MolesPerProduct = 15f;

    /// <summary>
    /// Brings the air back to what people breathe on a station.
    /// </summary>
    [DataField]
    public bool Restore;

    /// <summary>
    /// Heats or cools the air to this many kelvins.
    /// </summary>
    [DataField]
    public float? Temperature;
}
