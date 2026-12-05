using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// An ATM showing its cash printing animation. Removed once the animation is over.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AtmSystem))]
public sealed partial class AtmPrintingComponent : Component
{
    /// <summary>
    /// When the animation stops.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan End;
}
