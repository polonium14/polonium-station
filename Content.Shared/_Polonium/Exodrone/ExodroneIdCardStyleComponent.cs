using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Exodrone;

/// <summary>
/// An ID card with a look made by an artisan that a drone has met.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ExodroneIdCardStyleComponent : Component
{
    /// <summary>
    /// State in the RSI with card looks.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string State = string.Empty;
}
