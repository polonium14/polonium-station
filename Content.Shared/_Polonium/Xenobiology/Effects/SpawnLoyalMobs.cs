using Content.Shared.EntityEffects;
using Content.Shared.EntityTable.EntitySelectors;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Spawns creatures that never attack whoever caused the effect.
/// </summary>
public sealed partial class SpawnLoyalMobs : EntityEffectBase<SpawnLoyalMobs>
{
    [DataField(required: true)]
    public EntityTableSelector Table = default!;
}
