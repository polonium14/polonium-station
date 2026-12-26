using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// How a gun got into the registry.
/// </summary>
[Serializable, NetSerializable]
public enum GunRegistrySource : byte
{
    Equipment,
    Armory,
    Cargo,
}

/// <summary>
/// One gun in the station's registry.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct GunRegistryEntry(
    string Serial,
    string GunName,
    string Owner,
    GunRegistrySource Source,
    TimeSpan RegisteredAt);

/// <summary>
/// Sent by the criminal records console when the gun registry is opened.
/// </summary>
[Serializable, NetSerializable]
public sealed class GunRegistryRequestMessage : BoundUserInterfaceMessage;

/// <summary>
/// The whole registry, sent only to whoever asked for it.
/// </summary>
[Serializable, NetSerializable]
public sealed class GunRegistryMessage(List<GunRegistryEntry> entries) : BoundUserInterfaceMessage
{
    public readonly List<GunRegistryEntry> Entries = entries;
}

/// <summary>
/// Raised and broadcast once a cargo order has been spawned, before anyone can open it.
/// </summary>
/// <param name="Item">The crate or item.</param>
/// <param name="Requester">Who placed the order.</param>
[ByRefEvent]
public readonly record struct CargoOrderSpawnedEvent(EntityUid Item, string? Requester);

[Serializable, NetSerializable]
public sealed partial class FileSerialDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class RemoveLodgedBulletDoAfterEvent : SimpleDoAfterEvent;
