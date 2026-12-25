using Content.Shared._Polonium.Abductors;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Abductors;

/// <summary>
/// An objective the Curator hands out once the register is full: something about the crew that has to be tried out.
/// Every objective prototype with this component can be drawn.
/// </summary>
[RegisterComponent, Access(typeof(AbductorHypothesisSystem))]
public sealed partial class AbductorHypothesisComponent : Component
{
    /// <summary>
    /// What the Curator says when handing the hypothesis out.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<AbductorCuratorLinePrototype> Line;

    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> ConfirmedLine = "AbductorCuratorHypothesisConfirmed";

    /// <summary>
    /// Paid to the ship when the hypothesis is confirmed.
    /// </summary>
    [DataField]
    public int Credits = 2;

    [DataField]
    public float Weight = 1f;

    [ViewVariables]
    public float Progress;
}

/// <summary>
/// Confirmed by pulsing glands from the observation console under the stated conditions.
/// </summary>
[RegisterComponent, Access(typeof(AbductorHypothesisSystem))]
public sealed partial class AbductorPulseConditionComponent : Component
{
    /// <summary>
    /// How close to the specimen someone has to be to count as a witness.
    /// </summary>
    [DataField]
    public float Range = 5f;

    [DataField]
    public int MinWitnesses;

    [DataField]
    public int? MaxWitnesses;

    /// <summary>
    /// If set, only members of this department count as witnesses.
    /// </summary>
    [DataField]
    public ProtoId<DepartmentPrototype>? WitnessDepartment;

    /// <summary>
    /// How many different specimens have to be pulsed.
    /// </summary>
    [DataField]
    public int Specimens = 1;

    /// <summary>
    /// If set, all of the pulses have to fit in this much time.
    /// </summary>
    [DataField]
    public TimeSpan? Window;
}

/// <summary>
/// Confirmed by swapping the minds of two specimens. While it is the current hypothesis the chamber allows one swap.
/// </summary>
[RegisterComponent, Access(typeof(AbductorHypothesisSystem))]
public sealed partial class AbductorMindSwapConditionComponent : Component
{
    [DataField]
    public bool DifferentDepartments;
}

/// <summary>
/// Confirmed by entering more specimens into the register.
/// </summary>
[RegisterComponent, Access(typeof(AbductorHypothesisSystem))]
public sealed partial class AbductorCatalogueConditionComponent : Component
{
    [DataField]
    public int Specimens = 2;
}

/// <summary>
/// The last and largest objective of the research program: done once the ship's drive has held a resonance to the end.
/// </summary>
[RegisterComponent, Access(typeof(AbductorHypothesisSystem))]
public sealed partial class AbductorResonanceConditionComponent : Component
{
    [ViewVariables]
    public bool Done;
}

/// <summary>
/// The hypotheses of one abductor ship, kept on its grid.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(AbductorHypothesisSystem))]
public sealed partial class AbductorResearchProgramComponent : Component
{
    /// <summary>
    /// The register size that opens the hypotheses when the crew has no register objective to read it from.
    /// </summary>
    [DataField]
    public int FallbackQuota = 3;

    [DataField]
    public TimeSpan FirstDelay = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan NextDelay = TimeSpan.FromSeconds(45);

    /// <summary>
    /// How long a hypothesis has to stay before the crew may ask for another one instead.
    /// </summary>
    [DataField]
    public TimeSpan DropCooldown = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How many confirmed hypotheses it takes for the Curator to ask for the resonance.
    /// </summary>
    [DataField]
    public int FinalAfter = 4;

    /// <summary>
    /// The objective the crew gets on top of the hypotheses when the Curator asks for the resonance.
    /// </summary>
    [DataField]
    public EntProtoId FinalObjective = "AbductorResonanceObjective";

    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> FinalLine = "AbductorCuratorResonanceOpened";

    [DataField]
    public ProtoId<AbductorCuratorLinePrototype> FinalDoneLine = "AbductorCuratorResonanceDone";

    [ViewVariables]
    public bool FinalIssued;

    [ViewVariables]
    public bool FinalDone;

    /// <summary>
    /// The resonance objective as it sits in the objectives of each crew member.
    /// </summary>
    [ViewVariables]
    public readonly List<EntityUid> FinalObjectives = new();

    [ViewVariables]
    public bool Started;

    [ViewVariables]
    public EntProtoId? Current;

    [ViewVariables]
    public EntProtoId? Last;

    /// <summary>
    /// The current hypothesis as it sits in the objectives of each crew member.
    /// </summary>
    [ViewVariables]
    public readonly List<EntityUid> Objectives = new();

    [ViewVariables, AutoPausedField]
    public TimeSpan? NextAt;

    [ViewVariables, AutoPausedField]
    public TimeSpan IssuedAt;

    [ViewVariables]
    public int Catalogued;

    [ViewVariables]
    public readonly Dictionary<EntityUid, TimeSpan> Pulsed = new();

    /// <summary>
    /// Hypotheses that have not come up since the pool was last refilled.
    /// </summary>
    [ViewVariables]
    public readonly List<EntProtoId> Remaining = new();

    [ViewVariables]
    public int Confirmed;
}
