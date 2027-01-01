using Content.Shared.Roles.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.PulseDemon;

/// <summary>
/// Added to mind role entities to tag that they are a pulse demon. Keeps what the demon has done,
/// because its body is gone once it dies.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PulseDemonRoleComponent : BaseMindRoleComponent
{
    [DataField(required: true)]
    public List<EntProtoId> Objectives = new();

    [ViewVariables]
    public int HijackedApcs;

    /// <summary>
    /// Joules drained from batteries.
    /// </summary>
    [ViewVariables]
    public float Drained;
}
