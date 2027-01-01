using Content.Shared.Teleportation.Systems;
using Robust.Shared.Audio;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// How a replicator throws its prey across the grid, away from itself and from every nest.
/// </summary>
[RegisterComponent, Access(typeof(ReplicatorTeleportPreySystem))]
public sealed partial class ReplicatorTeleportPreyComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField]
    public TimeSpan ParalyzeDuration = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan ImmunityDuration = TimeSpan.FromSeconds(25);

    /// <summary>
    /// How far from the replicator the prey can be when the recall starts.
    /// </summary>
    [DataField]
    public float TargetRange = 12f;

    [DataField]
    public float RadiusMin = SharedRandomGridTeleportSystem.DefaultMinDistance;

    [DataField]
    public float RadiusMax = SharedRandomGridTeleportSystem.DefaultMaxDistance;

    /// <summary>
    /// Added to the radius every time there is no room for the prey in the previous ring.
    /// </summary>
    [DataField]
    public float RangeStep = 2f;

    [DataField]
    public float MaxRange = 28f;

    /// <summary>
    /// The prey never lands closer to a nest than this.
    /// </summary>
    [DataField]
    public float NestClearance = 18f;

    /// <summary>
    /// The longest side of a grid, in tiles, from which the teleport distances apply in full.
    /// On smaller grids the nest clearance and the rings shrink with it.
    /// </summary>
    [DataField]
    public float FullGridSize = 80f;

    /// <summary>
    /// How far the distances shrink at most on a small grid, as a fraction of the full ones.
    /// </summary>
    [DataField]
    public float MinScale = 0.4f;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/_Polonium/Effects/Replicators/teleport.ogg");
}
