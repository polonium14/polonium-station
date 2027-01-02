using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Aquarian;

/// <summary>
/// Raised on a chassis when liquid has been poured into its dome. It comes from the used container, or from the target.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class AquarianPourDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a chassis when its dome has been emptied.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class AquarianDrainDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a chassis when a tool or a length of wire has mended it.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class AquarianRepairDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a chassis when the used dome has been mounted on it.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class AquarianMountDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a folded chassis when it has been unfolded.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class AquarianUnfoldDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on a bare fish when it has been cut up.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class AquarianSliceDoAfterEvent : SimpleDoAfterEvent;
