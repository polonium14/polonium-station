using Content.Shared.Chemistry.Reaction;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Map;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Makes washed off blood glow, for luminol.
/// </summary>
[DataDefinition]
public sealed partial class RevealLatentBloodReaction : ITileReaction
{
    /// <summary>
    /// How much has to land on the tile.
    /// </summary>
    [DataField]
    public FixedPoint2 MinVolume = 1;

    /// <summary>
    /// How long the blood glows, in seconds.
    /// </summary>
    [DataField]
    public float Duration = 60f;

    FixedPoint2 ITileReaction.TileReact(TileRef tile,
        ReagentPrototype reagent,
        FixedPoint2 reactVolume,
        IEntityManager entityManager,
        List<ReagentData>? data)
    {
        if (reactVolume < MinVolume)
            return FixedPoint2.Zero;

        entityManager.System<LatentBloodSystem>().RevealTile(tile, Duration);
        return reactVolume;
    }
}

/// <summary>
/// Destroys the invisible trace left by washed off blood, for the harshest cleaning agents.
/// </summary>
[DataDefinition]
public sealed partial class EraseLatentBloodReaction : ITileReaction
{
    FixedPoint2 ITileReaction.TileReact(TileRef tile,
        ReagentPrototype reagent,
        FixedPoint2 reactVolume,
        IEntityManager entityManager,
        List<ReagentData>? data)
    {
        entityManager.System<LatentBloodSystem>().EraseTile(tile);
        return FixedPoint2.Zero;
    }
}

/// <summary>
/// Shows the fingerprints on everything lying on the tile, for silver nitrate.
/// </summary>
[DataDefinition]
public sealed partial class RevealFingerprintsReaction : ITileReaction
{
    /// <summary>
    /// How much has to land on the tile.
    /// </summary>
    [DataField]
    public FixedPoint2 MinVolume = 1;

    FixedPoint2 ITileReaction.TileReact(TileRef tile,
        ReagentPrototype reagent,
        FixedPoint2 reactVolume,
        IEntityManager entityManager,
        List<ReagentData>? data)
    {
        if (reactVolume < MinVolume)
            return FixedPoint2.Zero;

        var traces = entityManager.System<ForensicTracesSystem>();
        var revealed = false;
        foreach (var uid in entityManager.System<EntityLookupSystem>().GetLocalEntitiesIntersecting(tile, 0f, LookupFlags.Uncontained))
        {
            revealed |= traces.TryRevealFingerprints(uid);
        }

        return revealed ? reactVolume : FixedPoint2.Zero;
    }
}
