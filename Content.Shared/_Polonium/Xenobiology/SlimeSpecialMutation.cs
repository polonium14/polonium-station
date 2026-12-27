using Content.Shared.Maps;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// A breed that never comes from an ordinary mutation. Once the trigger happens to a slime, all of its offspring have it.
/// </summary>
[DataDefinition]
public sealed partial class SlimeSpecialMutation
{
    [DataField(required: true)]
    public ProtoId<SlimeBreedPrototype> Breed;

    [DataField(required: true)]
    public SlimeMutationTrigger Trigger = default!;

    /// <summary>
    /// How to get the breed, for the guidebook.
    /// </summary>
    [DataField(required: true)]
    public LocId Hint;

    /// <summary>
    /// The popup over the slime once it is ready.
    /// </summary>
    [DataField(required: true)]
    public LocId Popup;
}

[ImplicitDataDefinitionForInheritors]
public abstract partial class SlimeMutationTrigger;

/// <summary>
/// The slime starts feeding while standing on one of the tiles.
/// </summary>
public sealed partial class FeedOnTileTrigger : SlimeMutationTrigger
{
    [DataField(required: true)]
    public HashSet<ProtoId<ContentTileDefinition>> Tiles = new();
}

/// <summary>
/// The slime is close to something that bends gravity.
/// </summary>
public sealed partial class StrongGravityTrigger : SlimeMutationTrigger
{
    [DataField]
    public float Range = 3f;
}

/// <summary>
/// Someone gives the slime an item, which disappears.
/// </summary>
public sealed partial class AbsorbItemTrigger : SlimeMutationTrigger
{
    [DataField(required: true)]
    public EntityWhitelist Item = new();
}

/// <summary>
/// The slime gets burnt badly in a short time and lives.
/// </summary>
public sealed partial class BurnTrigger : SlimeMutationTrigger
{
    /// <summary>
    /// Heat damage within a few seconds, that is during the current and the previous update of the slime.
    /// </summary>
    [DataField]
    public float Damage = 50f;
}
