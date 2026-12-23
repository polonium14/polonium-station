using Content.Shared._Polonium.Radar;

namespace Content.Client.Shuttles.BUI;

public sealed partial class RadarConsoleBoundUserInterface
{
    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is RadarTrackersMessage trackers)
            _window?.UpdateTrackers(trackers.Trackers);
    }
}
