using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Photography;

/// <summary>
/// Facts about whoever a photograph shows, frozen when the shutter was pressed.
/// Faxed copies do not have it, so it also tells an original from a copy.
/// </summary>
[RegisterComponent, Access(typeof(PoloniumPhotographySystem))]
public sealed partial class PhotographSubjectComponent : Component
{
    [DataField]
    public EntityUid Subject;

    [DataField]
    public bool Alive;

    /// <summary>
    /// Prototype of the station beacon nearest to the subject.
    /// </summary>
    [DataField]
    public EntProtoId? Beacon;
}
