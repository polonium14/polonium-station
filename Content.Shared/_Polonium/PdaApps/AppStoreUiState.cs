using Content.Shared.CartridgeLoader;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.PdaApps;

[Serializable, NetSerializable]
public sealed class AppStoreUiState(bool connected, List<AppStoreEntry> apps, int used, int? capacity) : BoundUserInterfaceState
{
    /// <summary>
    /// Whether the PDA is in reach of a working app server.
    /// </summary>
    public readonly bool Connected = connected;

    public readonly List<AppStoreEntry> Apps = apps;

    /// <summary>
    /// Used memory of the PDA in MB.
    /// </summary>
    public readonly int Used = used;

    /// <summary>
    /// Memory of the PDA in MB, or null if it's unlimited.
    /// </summary>
    public readonly int? Capacity = capacity;

    /// <summary>
    /// The program being downloaded, if any.
    /// </summary>
    public AppStoreDownload? Download;

    /// <summary>
    /// Why the last download failed, if it did.
    /// </summary>
    public LocId? Error;
}

[Serializable, NetSerializable]
public readonly record struct AppStoreEntry(EntProtoId App, int Size, AppStoreEntryStatus Status);

/// <summary>
/// A download in progress. The times are <see cref="Robust.Shared.Timing.IGameTiming.CurTime"/>, so the client can show progress by itself.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct AppStoreDownload(EntProtoId App, TimeSpan Start, TimeSpan End);

[Serializable, NetSerializable]
public enum AppStoreEntryStatus : byte
{
    Available,
    Installed,
    NoAccess,
    NoSpace,
}

[Serializable, NetSerializable]
public sealed class AppStoreDownloadMessage(EntProtoId app) : CartridgeMessageEvent
{
    public readonly EntProtoId App = app;
}

[Serializable, NetSerializable]
public sealed class AppStoreCancelMessage : CartridgeMessageEvent;
