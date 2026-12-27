using Content.Shared.EntityEffects;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crystal that keeps applying effects to itself. Most of them reach out to whoever is near.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimePylonSystem))]
public sealed partial class SlimePylonComponent : Component
{
    [DataField]
    public EntityEffect[] Effects = [];

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextEffects;

    /// <summary>
    /// How many times the crystal works before it falls apart. It never does without this.
    /// </summary>
    [DataField]
    public int? Uses;
}
