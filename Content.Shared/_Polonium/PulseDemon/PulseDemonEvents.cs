using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.PulseDemon;

public sealed partial class PulseDemonWhisperActionEvent : EntityTargetActionEvent;

public sealed partial class PulseDemonCycleCameraActionEvent : InstantActionEvent;

public sealed partial class PulseDemonToggleDrainActionEvent : InstantActionEvent;

public sealed partial class PulseDemonToggleSelfSustainActionEvent : InstantActionEvent;

public sealed partial class PulseDemonToggleStrongShocksActionEvent : InstantActionEvent;

public sealed partial class PulseDemonCableHopActionEvent : WorldTargetActionEvent;

public sealed partial class PulseDemonEmagActionEvent : EntityTargetActionEvent;

public sealed partial class PulseDemonEmpActionEvent : WorldTargetActionEvent;

public sealed partial class PulseDemonOverloadActionEvent : EntityTargetActionEvent;

public sealed partial class PulseDemonRemoteHijackActionEvent : EntityTargetActionEvent;

public sealed partial class PulseDemonRemoteDrainActionEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class PulseDemonHijackDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Raised on the demon that bought a change of its body in the store.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class PulseDemonBodyUpgradeEvent : EntityEventArgs
{
    [DataField(required: true)]
    public PulseDemonUpgrade Upgrade;

    /// <summary>
    /// How much the upgrade adds, or what it multiplies by for <see cref="PulseDemonUpgrade.MaxHealth"/>.
    /// </summary>
    [DataField(required: true)]
    public float Amount;
}

/// <summary>
/// Raised on the demon that bought an upgrade of one of its abilities in the store.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class PulseDemonAbilityUpgradeEvent : EntityEventArgs
{
    [DataField(required: true)]
    public EntProtoId Action;

    /// <summary>
    /// What the cooldown is divided by.
    /// </summary>
    [DataField]
    public float CooldownDivisor = 1.5f;
}

[Serializable, NetSerializable]
public enum PulseDemonUpgrade : byte
{
    /// <summary>Seconds off the hijack time.</summary>
    HijackSpeed,

    /// <summary>Joules more drained every cycle.</summary>
    Drain,

    /// <summary>Multiplier of the health.</summary>
    MaxHealth,

    /// <summary>Health more every cycle with power.</summary>
    Regeneration,

    /// <summary>Health less lost every cycle without power.</summary>
    Endurance,

    /// <summary>Joules more from cables every cycle.</summary>
    CableCharge,

    /// <summary>Joules more that fit.</summary>
    Capacity,

    /// <summary>Speed outside of cables.</summary>
    OffCableSpeed,
}
