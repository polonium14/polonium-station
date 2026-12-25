using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Salvage;

/// <summary>
/// A grid pulled in by the salvage magnet, from the moment the magnet holds it until it is deleted.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class MagnetObjectComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Station;

    [DataField, AutoNetworkedField]
    public MagnetObjectState State;

    [DataField]
    public EntityUid? Buoy;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan DriftStart;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan DriftEnd;

    [DataField]
    public Vector2 DriftDirection;
}

[Serializable, NetSerializable]
public enum MagnetObjectState : byte
{
    Held,
    Moored,
    Drifting,
}
