using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// Points the replicator towards the nearest living crew member.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ReplicatorTrackerComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    [ViewVariables, AutoNetworkedField]
    public MapCoordinates Target = MapCoordinates.Nullspace;

    /// <summary>
    /// The pointer hides once the target is closer than this.
    /// </summary>
    [DataField]
    public float MinDistance = 6f;
}
