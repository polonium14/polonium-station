using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// An egg of an eldritch horror. Once it ripens, a ghost can hatch from it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class HorrorEggComponent : Component
{
    [DataField]
    public TimeSpan RipenTime = TimeSpan.FromMinutes(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? RipensAt;

    /// <summary>
    /// Added when the egg ripens: the ghost role and its spawner.
    /// </summary>
    [DataField(required: true)]
    public ComponentRegistry RipeComponents = new();
}
