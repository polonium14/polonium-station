using Content.Shared.EntityEffects;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Applies effects to a living creature that the target is pulling, and to the target itself.
/// </summary>
public sealed partial class PulledEffects : EntityEffectBase<PulledEffects>
{
    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    [DataField(required: true)]
    public EntityEffect[] SelfEffects = [];
}
