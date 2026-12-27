using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Spawns something on every free tile around the target that is not behind a wall.
/// </summary>
public sealed partial class SpawnAround : EntityEffectBase<SpawnAround>
{
    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// The distance from the target in tiles. A ring has the same value here and in <see cref="MaxRadius"/>.
    /// </summary>
    [DataField]
    public int MinRadius = 1;

    [DataField]
    public int MaxRadius = 1;
}
