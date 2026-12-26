using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// Added to mind role entities to tag that they are an eldritch horror.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class HorrorRoleComponent : BaseMindRoleComponent
{
    [DataField(required: true)]
    public List<EntProtoId> Objectives = new();
}
