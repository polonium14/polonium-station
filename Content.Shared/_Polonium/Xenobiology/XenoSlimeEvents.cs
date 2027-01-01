using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// A player-controlled slime tries to feed on something.
/// </summary>
public sealed partial class XenoSlimeLatchActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class XenoSlimeLatchDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a slime right before it is replaced with its offspring.
/// </summary>
[ByRefEvent]
public readonly record struct XenoSlimeSplitEvent(List<EntityUid> Offspring);

/// <summary>
/// Raised on a slime that has just started to feed.
/// </summary>
[ByRefEvent]
public readonly record struct XenoSlimeLatchedEvent(EntityUid Victim);

[Serializable, NetSerializable]
public sealed partial class SlimeScannerDoAfterEvent : SimpleDoAfterEvent;
