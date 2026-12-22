using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Objectives.Traitor;

/// <summary>Finished planting an objective device.</summary>
[Serializable, NetSerializable]
public sealed partial class ObjectiveDevicePlantDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished taking a planted objective device off.</summary>
[Serializable, NetSerializable]
public sealed partial class ObjectiveDeviceRemoveDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished copying data from a machine.</summary>
[Serializable, NetSerializable]
public sealed partial class DataExtractorDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished hacking a communications console with the interceptor.</summary>
[Serializable, NetSerializable]
public sealed partial class CommsInterceptorDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished adding a made up person to the station records.</summary>
[Serializable, NetSerializable]
public sealed partial class RecordForgerDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished spreading a contact poison on an item.</summary>
[Serializable, NetSerializable]
public sealed partial class PoisonPaperDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished pulling the black box out of its machine.</summary>
[Serializable, NetSerializable]
public sealed partial class BlackBoxRemoveDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finished one step of taking the core out of a nuke.</summary>
[Serializable, NetSerializable]
public sealed partial class NukeCoreStepDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public enum PoisonPaperVisuals : byte
{
    Used,
}

/// <summary>
/// Raised on an item after somebody cleaned it with soap or a similar tool.
/// </summary>
[ByRefEvent]
public readonly record struct ItemCleanedEvent(EntityUid User);
