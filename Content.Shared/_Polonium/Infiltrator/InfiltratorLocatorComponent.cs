using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// Shows its owner an alert with an arrow towards the target picked in the infiltrator implant.
/// The server only sends the direction, so the client never learns where exactly the target is.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class InfiltratorLocatorComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype> Alert = "InfiltratorLocator";

    /// <summary>
    /// What the locator tracks: the index of a team task or one of the constants of this component.
    /// </summary>
    [ViewVariables]
    public int Target = ShuttleTarget;

    [ViewVariables, AutoNetworkedField]
    public InfiltratorLocatorState State = InfiltratorLocatorState.Lost;

    /// <summary>
    /// World direction to the target, rounded to one of the 16 arrows. Arrow 0 points down, every next one is
    /// turned counterclockwise.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public byte Direction;

    public const int ShuttleTarget = -1;

    public const int Directions = 16;

    public override bool SendOnlyToOwner => true;
}

[Serializable, NetSerializable]
public enum InfiltratorLocatorState : byte
{
    /// <summary>
    /// The target does not exist or is on another map.
    /// </summary>
    Lost,

    /// <summary>
    /// The target is within arm's reach.
    /// </summary>
    Here,

    Direction,
}
