using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// Remembers which installed programs are shown on the PDA's home screen.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(PdaHomeScreenSystem))]
public sealed partial class PdaHomeScreenComponent : Component
{
    /// <summary>
    /// Programs on the home screen in display order. Starts with everything the PDA comes with.
    /// Uninstalled ones may stay here, use <see cref="PdaHomeScreenSystem.GetHomePrograms"/> to skip them.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<EntProtoId> Apps = new();
}
