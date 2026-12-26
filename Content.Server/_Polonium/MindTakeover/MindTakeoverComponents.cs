using Content.Shared.FixedPoint;

namespace Content.Server._Polonium.MindTakeover;

/// <summary>
/// A body moved by someone else's mind, with its owner's locked inside.
/// </summary>
[RegisterComponent, Access(typeof(MindTakeoverSystem))]
public sealed partial class MindTakeoverComponent : Component
{
    [ViewVariables]
    public EntityUid Driver;

    [ViewVariables]
    public EntityUid DriverMind;

    [ViewVariables]
    public EntityUid Captive;

    [ViewVariables]
    public EntityUid OwnerMind;

    [ViewVariables]
    public FixedPoint2 Damage;

    [ViewVariables]
    public bool Ending;
}

/// <summary>
/// The mind of a taken over body. It sees everything and can do nothing.
/// </summary>
[RegisterComponent, Access(typeof(MindTakeoverSystem))]
public sealed partial class CaptiveMindComponent : Component
{
    [ViewVariables]
    public EntityUid Body;
}

/// <summary>
/// Raised on the driver right before its mind moves into the body.
/// </summary>
[ByRefEvent]
public readonly record struct MindTakeoverStartedEvent(EntityUid Body);

/// <summary>
/// Raised on the driver once its mind is back, before the owner gets the body.
/// </summary>
[ByRefEvent]
public readonly record struct MindTakeoverEndedEvent(EntityUid Body);

/// <summary>
/// Raised on the driver when a mindshield gets into the body it moves.
/// </summary>
[ByRefEvent]
public readonly record struct MindTakeoverShieldedEvent(EntityUid Body);
