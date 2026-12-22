using Content.Shared.Atmos;
using Content.Shared.Body;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Requires having a number of matching things, either on the owner or around their planted steal area.
/// The number comes from <c>NumberObjective</c>.
/// </summary>
[RegisterComponent, Access(typeof(HoldItemsConditionSystem))]
public sealed partial class HoldItemsConditionComponent : Component
{
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// If not empty, only organs of these categories count.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<OrganCategoryPrototype>> OrganCategories = new();

    /// <summary>
    /// If set, only gas tanks with at least <see cref="MinMoles"/> of this gas count.
    /// </summary>
    [DataField]
    public Gas? TankGas;

    /// <summary>
    /// How much of <see cref="TankGas"/> the tank needs.
    /// </summary>
    [DataField]
    public float MinMoles;

    /// <summary>
    /// If true, only dead bodies count.
    /// </summary>
    [DataField]
    public bool RequireDead;

    /// <summary>
    /// If true, counts things around the owner's steal areas instead of the ones carried by the owner.
    /// </summary>
    [DataField]
    public bool InStealArea;
}

/// <summary>
/// Requires carrying a working station AI, for example on an intellicard.
/// </summary>
[RegisterComponent, Access(typeof(HoldItemsConditionSystem))]
public sealed partial class HoldStationAiConditionComponent : Component;
