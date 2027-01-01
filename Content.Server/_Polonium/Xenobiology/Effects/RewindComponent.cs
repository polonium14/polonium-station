using Content.Shared.Damage;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Effects;

/// <summary>
/// Something that is about to go back in time.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(RewindSystem))]
public sealed partial class RewindComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndsAt;

    /// <summary>
    /// Where it goes back to.
    /// </summary>
    [ViewVariables]
    public EntityCoordinates Coordinates;

    /// <summary>
    /// The damage it had then.
    /// </summary>
    [ViewVariables]
    public DamageSpecifier Damage = new();

    [ViewVariables]
    public EntProtoId Effect;
}
