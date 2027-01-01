using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// Lets the colossus plant the beacon that ends the round with the assimilation of the station.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorColossusAssimilationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Beacon;

    [DataField]
    public TimeSpan BeaconDelay = TimeSpan.FromSeconds(8);

    [DataField]
    public FixedPoint2 BeaconDamageThreshold = 40;

    [ViewVariables]
    public EntityUid? BeaconEntity;
}
