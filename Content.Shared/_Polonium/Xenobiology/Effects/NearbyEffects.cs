using Content.Shared.EntityEffects;
using Content.Shared.Whitelist;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Applies other effects to everything around the target that is not behind a wall.
/// </summary>
public sealed partial class NearbyEffects : EntityEffectBase<NearbyEffects>
{
    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    [DataField]
    public float Radius = 3f;

    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Leaves out whoever caused the effect.
    /// </summary>
    [DataField]
    public bool SparesUser;
}
