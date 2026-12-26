using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.PulseDemon;

/// <summary>
/// What a pulse demon has to pay for an ability and what using it needs.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedPulseDemonSystem))]
public sealed partial class PulseDemonActionComponent : Component
{
    /// <summary>
    /// Joules spent when the ability works.
    /// </summary>
    [DataField]
    public float Cost;

    /// <summary>
    /// Only works in a hijacked APC.
    /// </summary>
    [DataField]
    public bool NeedsHijackedApc;

    /// <summary>
    /// How long the demon can't hide after using it.
    /// </summary>
    [DataField]
    public TimeSpan RevealTime;

    /// <summary>
    /// How many times it was upgraded.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Level;
}
