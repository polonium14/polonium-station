using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Radar;

/// <summary>
/// Sent to everyone looking at a mass scanner with the trackers it picks up right now.
/// </summary>
[Serializable, NetSerializable]
public sealed class RadarTrackersMessage(List<RadarTrackerData> trackers) : BoundUserInterfaceMessage
{
    public readonly List<RadarTrackerData> Trackers = trackers;
}

[Serializable, NetSerializable]
public readonly record struct RadarTrackerData(NetCoordinates Coordinates, string? Label);
