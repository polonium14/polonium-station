using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Medical.PatientIntake;

/// <summary>
/// Slows a freshly delivered patient's metabolism like a stasis bed, so the medics have time
/// to move them off the tray. Removed when <see cref="End"/> passes.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(PatientIntakeStasisSystem))]
public sealed partial class PatientIntakeStasisComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Multiplier = 10f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan End;
}
