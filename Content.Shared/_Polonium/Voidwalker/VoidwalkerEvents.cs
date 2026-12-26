using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Voidwalker;

public sealed partial class VoidwalkerDiveActionEvent : InstantActionEvent;
public sealed partial class VoidwalkerNebulaJumpActionEvent : InstantActionEvent;
public sealed partial class VoidwalkerCamouflageActionEvent : InstantActionEvent;
public sealed partial class VoidwalkerUnsettleActionEvent : EntityTargetActionEvent;
public sealed partial class VoidwalkerTelepathyActionEvent : EntityTargetActionEvent;
public sealed partial class VoidwalkerKidnapActionEvent : EntityTargetActionEvent;
public sealed partial class VoidwalkerConvertActionEvent : EntityTargetActionEvent;
public sealed partial class VoidwalkerDashActionEvent : WorldTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerDiveDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerSurfaceDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerUnsettleDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerKidnapDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class VoidwalkerConvertDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class CosmicSkullDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class SqueezeThroughGlassDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class NebulaCleanDoAfterEvent : SimpleDoAfterEvent;
