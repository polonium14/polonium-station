namespace Content.Shared._Polonium.PulseDemon;

/// <summary>
/// An APC hijacked by a pulse demon. It stays that way until someone takes the APC apart or the demon dies.
/// </summary>
[RegisterComponent, Access(typeof(SharedPulseDemonSystem))]
public sealed partial class PulseDemonHijackedApcComponent : Component
{
    [ViewVariables]
    public EntityUid Demon;
}
