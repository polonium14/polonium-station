using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// One of the sides in a Gun Deathmatch match between teams.
/// </summary>
[Prototype]
public sealed partial class GunDeathmatchTeamPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Name of the team in the interface, the announcements and the results.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Colour of everything that belongs to the team in the interface.
    /// </summary>
    [DataField(required: true)]
    public Color Color;

    /// <summary>
    /// State of the icon that members of the team see over one another.
    /// </summary>
    [DataField(required: true)]
    public string Mark = string.Empty;

    /// <summary>
    /// Clothes of the team, worn instead of those of the match.
    /// </summary>
    [DataField]
    public ProtoId<StartingGearPrototype>? Gear;
}
