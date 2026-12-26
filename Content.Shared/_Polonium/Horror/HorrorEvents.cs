using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Horror;

public sealed partial class HorrorInfestActionEvent : EntityTargetActionEvent;
public sealed partial class HorrorHideActionEvent : InstantActionEvent;
public sealed partial class HorrorFaceLeapActionEvent : EntityTargetActionEvent;
public sealed partial class HorrorLetGoActionEvent : InstantActionEvent;
public sealed partial class HorrorLeaveHostActionEvent : InstantActionEvent;
public sealed partial class HorrorChemicalsMenuActionEvent : InstantActionEvent;
public sealed partial class HorrorScanHostActionEvent : InstantActionEvent;
public sealed partial class HorrorTakeControlActionEvent : InstantActionEvent;
public sealed partial class HorrorReleaseControlActionEvent : InstantActionEvent;
public sealed partial class HorrorResistControlActionEvent : InstantActionEvent;
public sealed partial class HorrorLayEggActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class HorrorInfestDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class HorrorLeapDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class HorrorTearOffDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class HorrorLeaveHostDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class HorrorLayEggDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public enum HorrorChemicalsUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class HorrorInjectChemicalMessage(ProtoId<HorrorChemicalPrototype> chemical) : BoundUserInterfaceMessage
{
    public readonly ProtoId<HorrorChemicalPrototype> Chemical = chemical;
}

[Serializable, NetSerializable]
public sealed class HorrorChemicalsBoundUserInterfaceState(int stored) : BoundUserInterfaceState
{
    public readonly int Stored = stored;
}
