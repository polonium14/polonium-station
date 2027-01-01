using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Replicator.Colossus;

public sealed partial class ReplicatorColossusPulseActionEvent : InstantActionEvent;

public sealed partial class ReplicatorColossusSweepActionEvent : InstantActionEvent;

public sealed partial class ReplicatorColossusBeaconActionEvent : WorldTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class ReplicatorColossusPulseDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ReplicatorColossusBeaconDoAfterEvent : DoAfterEvent
{
    [DataField]
    public NetCoordinates Location;

    private ReplicatorColossusBeaconDoAfterEvent()
    {
    }

    public ReplicatorColossusBeaconDoAfterEvent(NetCoordinates location)
    {
        Location = location;
    }

    public override DoAfterEvent Clone() => this;
}

[Serializable, NetSerializable]
public sealed partial class ReplicatorColossusInsertPartDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ReplicatorColossusCoreStudyDoAfterEvent : SimpleDoAfterEvent;
