using Robust.Client.Graphics;

namespace Content.Client._Polonium.Replicator.Colossus;

public sealed partial class ReplicatorAssimilationWaveSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay.AddOverlay(new ReplicatorAssimilationWaveOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay<ReplicatorAssimilationWaveOverlay>();
    }
}
