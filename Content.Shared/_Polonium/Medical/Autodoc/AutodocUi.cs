using Content.Shared.Mobs;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Medical.Autodoc;

[Serializable, NetSerializable]
public enum AutodocUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum AutodocRowState : byte
{
    Pending,
    Running,
    Done,

    /// <summary>
    /// Left out of a free revival: the woken patient pays for it.
    /// </summary>
    Later,
}

[Serializable, NetSerializable]
public sealed record AutodocRow(AutodocProcedure Procedure, string Text, float Seconds, int Price, AutodocRowState State);

[Serializable, NetSerializable]
public sealed class AutodocBuiState : BoundUserInterfaceState
{
    /// <summary>
    /// Null when nobody is strapped to the table or bed.
    /// </summary>
    public string? Patient;

    public MobState PatientState;

    /// <summary>
    /// The patient's total damage, shown while a revival is planned.
    /// </summary>
    public float Damage;

    public List<AutodocRow> Rows = new();

    /// <summary>
    /// What only a surgeon can fix.
    /// </summary>
    public List<string> ForSurgeon = new();

    /// <summary>
    /// Owner of the account of the card in the slot, or null without a card or an account.
    /// </summary>
    public string? CardOwner;

    /// <summary>
    /// The PIN of the card in the slot was entered.
    /// </summary>
    public bool CardUnlocked;

    /// <summary>
    /// Balance of the card's account, known only once the PIN was entered.
    /// </summary>
    public int Balance;

    public int ScanPrice;
    public bool Running;

    /// <summary>
    /// The plan is a free revival.
    /// </summary>
    public bool Revival;

    /// <summary>
    /// The running treatment is free.
    /// </summary>
    public bool Free;

    /// <summary>
    /// Share of the running procedure done, 0 to 1.
    /// </summary>
    public float Progress;

    public float SecondsLeft;

    /// <summary>
    /// Why the last treatment ended.
    /// </summary>
    public string? Status;

    /// <summary>
    /// The last treatment ended early.
    /// </summary>
    public bool StatusError;
}

/// <summary>
/// Whether the viewer has the access that makes the treatment free: sent to each viewer on their own.
/// </summary>
[Serializable, NetSerializable]
public sealed class AutodocViewerMessage(bool medic) : BoundUserInterfaceMessage
{
    public readonly bool Medic = medic;
}

[Serializable, NetSerializable]
public sealed class AutodocUnlockMessage(string pin) : BoundUserInterfaceMessage
{
    public readonly string Pin = pin;
}

[Serializable, NetSerializable]
public sealed class AutodocEjectMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class AutodocStartMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class AutodocStopMessage : BoundUserInterfaceMessage;
