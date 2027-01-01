using Robust.Client.Graphics;

namespace Content.Client._Polonium.Replicator;

public sealed partial class ReplicatorSensorOverlaySystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new ReplicatorSensorOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<ReplicatorSensorOverlay>();
    }
}
