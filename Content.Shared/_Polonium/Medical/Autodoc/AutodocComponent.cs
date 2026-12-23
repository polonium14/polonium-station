using Content.Shared.Access;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Medical.Autodoc;

/// <summary>
/// An automatic surgeon for the patient strapped to an operating table next to it. It scans the patient,
/// lists what the health analyzer would flag and treats it step by step, slower than a surgeon.
/// Free for medical staff, paid otherwise from the ID card in its slot, unlocked with the PIN.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class AutodocComponent : Component
{
    /// <summary>
    /// The ItemSlots slot for the ID card that pays for a treatment.
    /// </summary>
    public const string CardSlotId = "Autodoc-card";

    /// <summary>
    /// Price and duration of every procedure the autodoc can do. A procedure missing here is never done.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<AutodocProcedure, AutodocProcedureData> Procedures = new();

    /// <summary>
    /// Paid once when a paid treatment starts.
    /// </summary>
    [DataField]
    public int ScanPrice = 10;

    /// <summary>
    /// Whoever has this access starts the treatment for free.
    /// </summary>
    [DataField]
    public ProtoId<AccessLevelPrototype> FreeAccess = "Medical";

    /// <summary>
    /// The department account paid treatments go to.
    /// </summary>
    [DataField]
    public ProtoId<CargoAccountPrototype> Account = "Medical";

    /// <summary>
    /// How far the operating table may stand from the autodoc.
    /// </summary>
    [DataField]
    public float TableRange = 1.5f;

    /// <summary>
    /// The patient being treated.
    /// </summary>
    [ViewVariables]
    public EntityUid? Patient;

    /// <summary>
    /// The card that pays for every procedure when <see cref="Free"/> is false.
    /// </summary>
    [ViewVariables]
    public EntityUid? Payer;

    /// <summary>
    /// The card in the slot whose PIN was entered. The card leaving the slot, or everyone closing the window,
    /// ends it.
    /// </summary>
    [ViewVariables]
    public EntityUid? UnlockedCard;

    [ViewVariables]
    public bool Free;

    /// <summary>
    /// Procedures still to do, in order. The first one is running.
    /// </summary>
    [ViewVariables]
    public List<AutodocTask> Queue = new();

    /// <summary>
    /// Procedures of the running treatment already done, for the window.
    /// </summary>
    [ViewVariables]
    public List<AutodocTask> Done = new();

    /// <summary>
    /// When the running procedure ends.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan StepEnd;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUiUpdate;

    /// <summary>
    /// Why the last treatment ended, shown in the window.
    /// </summary>
    [ViewVariables]
    public string? Status;

    /// <summary>
    /// The last treatment ended early.
    /// </summary>
    [ViewVariables]
    public bool StatusError;
}

/// <summary>
/// In the order the autodoc does them: the bleeding stops and the blood is back before a revival,
/// so a revived patient doesn't bleed out again.
/// </summary>
[Serializable, NetSerializable]
public enum AutodocProcedure : byte
{
    StopBleeding,
    Blood,
    Revive,
    RepairOrgan,
    SetBone,
    CloseIncision,
    RemoveForeignObject,
    Dialysis,
    TreatWounds,
    Eyes,
}

[DataDefinition]
public sealed partial class AutodocProcedureData
{
    [DataField(required: true)]
    public int Price;

    [DataField(required: true)]
    public TimeSpan Duration;
}

/// <param name="Target">The organ or body part the procedure works on, if it is about one.</param>
public sealed record AutodocTask(AutodocProcedure Procedure, EntityUid? Target, string? Subject);
