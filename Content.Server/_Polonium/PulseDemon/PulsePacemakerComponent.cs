using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// A heart left by a pulse demon. Whoever has it inside doesn't get electrocuted and slowly charges the batteries they carry.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(PulsePacemakerSystem))]
public sealed partial class PulsePacemakerComponent : Component
{
    [ViewVariables]
    public EntityUid? Body;

    /// <summary>
    /// The part of the full battery charged each time.
    /// </summary>
    [DataField]
    public float ChargePart = 0.05f;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCharge;
}

/// <summary>
/// Someone with a <see cref="PulsePacemakerComponent"/> inside.
/// </summary>
[RegisterComponent, Access(typeof(PulsePacemakerSystem))]
public sealed partial class PulsePacemakerBearerComponent : Component;
