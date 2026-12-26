using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Navigation;

/// <summary>
/// Shows its owner an alert with arrows towards the station and the mining shuttle.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NavigationAlertComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype> Alert = "Navigation";
}
