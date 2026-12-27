using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Voidwalker;

/// <summary>
/// Put on somebody a voidwalker has just hit: while they are helpless, nothing can finish them off.
/// </summary>
[RegisterComponent, Access(typeof(VoidwalkerSystem)), AutoGenerateComponentPause]
public sealed partial class VoidGraspComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan Until;
}

/// <summary>
/// The map kidnapped people are kept on. It only exists while somebody is there.
/// </summary>
[RegisterComponent, Access(typeof(VoidRealmSystem))]
public sealed partial class VoidRealmComponent : Component
{
    /// <summary>
    /// From the center to the edge, in tiles. Whoever crosses an edge comes back on the other side.
    /// </summary>
    [DataField]
    public float HalfSize = 17f;

    [DataField]
    public EntProtoId Wisp = "PoloniumVoidWisp";

    [DataField]
    public EntProtoId Orb = "PoloniumVoidOrb";

    [DataField]
    public int Orbs = 6;
}

/// <summary>
/// The shape a kidnapped person has in the void. They are inside it, and it decides when they go home.
/// </summary>
[RegisterComponent, Access(typeof(VoidRealmSystem)), AutoGenerateComponentPause]
public sealed partial class VoidWispComponent : Component
{
    public const string ContainerId = "void_wisp";

    [DataField]
    public TimeSpan Stay = TimeSpan.FromSeconds(60);

    [DataField]
    public float OrbRange = 1f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReturnAt;

    [ViewVariables]
    public EntityUid Captive;

    /// <summary>
    /// Where the person was taken from, the last resort if there is no station to go back to.
    /// </summary>
    [ViewVariables]
    public EntityCoordinates Origin;

    [ViewVariables]
    public EntityUid? Station;
}

/// <summary>
/// Somebody inside a void wisp. Nothing can hurt them there.
/// </summary>
[RegisterComponent, Access(typeof(VoidRealmSystem))]
public sealed partial class VoidCaptiveComponent : Component
{
    [ViewVariables]
    public EntityUid Wisp;
}

/// <summary>
/// A light in the void that heals whoever reaches it.
/// </summary>
[RegisterComponent, Access(typeof(VoidRealmSystem))]
public sealed partial class VoidOrbComponent : Component
{
    [DataField]
    public float Healing = 15f;
}
