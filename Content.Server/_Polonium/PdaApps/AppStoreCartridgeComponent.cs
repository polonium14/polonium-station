using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.PdaApps;

/// <summary>
/// PDA program that downloads other programs from the station's app server.
/// </summary>
[RegisterComponent, Access(typeof(AppStoreCartridgeSystem))]
public sealed partial class AppStoreCartridgeComponent : Component
{
    /// <summary>
    /// Download speed in MB per second.
    /// </summary>
    [DataField]
    public float DownloadSpeed = 10f;

    /// <summary>
    /// Why the last download failed, if it did.
    /// </summary>
    [ViewVariables]
    public LocId? Error;
}

/// <summary>
/// Added to an <see cref="AppStoreCartridgeComponent"/> program while it downloads something.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AppStoreCartridgeSystem))]
public sealed partial class AppStoreDownloadComponent : Component
{
    /// <summary>
    /// The program being downloaded.
    /// </summary>
    [DataField]
    public EntProtoId App;

    /// <summary>
    /// The server it's downloaded from.
    /// </summary>
    [DataField]
    public EntityUid Server;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan StartTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// How often the connection to the server is checked.
    /// </summary>
    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(0.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}
