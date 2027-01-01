using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// Marks the body of a Syndicate infiltrator.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class InfiltratorComponent : Component
{
    /// <summary>
    /// The game rule of the team, only set on the server.
    /// </summary>
    [ViewVariables]
    public EntityUid? Rule;

    public override bool SendOnlyToOwner => true;
}
