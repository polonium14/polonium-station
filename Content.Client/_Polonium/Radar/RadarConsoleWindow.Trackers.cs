using Content.Shared._Polonium.Radar;

namespace Content.Client.Shuttles.UI;

public sealed partial class RadarConsoleWindow
{
    public void UpdateTrackers(List<RadarTrackerData> trackers)
    {
        RadarScreen.UpdateTrackers(trackers);
    }
}
