using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// An objective shared by a whole infiltration team.
/// </summary>
[RegisterComponent, Access(typeof(InfiltratorObjectiveSystem), typeof(InfiltratorRuleSystem))]
public sealed partial class InfiltratorObjectiveComponent : Component
{
    /// <summary>
    /// The game rule of the team.
    /// </summary>
    [ViewVariables]
    public EntityUid? Rule;

    /// <summary>
    /// Progress that no longer changes, because the objective was completed for good or the mission is over.
    /// </summary>
    [ViewVariables]
    public float? Frozen;

    /// <summary>
    /// What is delivered to the base for this objective.
    /// </summary>
    [DataField]
    public EntProtoId? Equipment;

    /// <summary>
    /// What the uplink radio says when the objective is completed.
    /// </summary>
    [DataField]
    public LocId? CompletedMessage;
}

/// <summary>
/// Requires taking over a station AI with an <see cref="Content.Shared._Polonium.Infiltrator.AiHijackDeviceComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class InfiltratorHijackConditionComponent : Component;

/// <summary>
/// Requires draining energy from the station with an <see cref="InfiltratorPowerSinkComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(InfiltratorObjectiveSystem))]
public sealed partial class InfiltratorEnergyConditionComponent : Component
{
    /// <summary>
    /// The least energy the team can be asked for, in joules.
    /// </summary>
    [DataField]
    public float MinEnergy = 25_000_000f;

    [DataField]
    public float MaxEnergy = 100_000_000f;

    /// <summary>
    /// The energy rolled for this objective, in joules.
    /// </summary>
    [ViewVariables]
    public float Energy;

    [ViewVariables]
    public float Drained;

    [DataField]
    public LocId Title = "infiltrator-objective-energy-title";
}

/// <summary>
/// Requires keeping the target of the objective alive on the cruiser or in the base for a while.
/// </summary>
[RegisterComponent, Access(typeof(InfiltratorObjectiveSystem))]
public sealed partial class InfiltratorKidnapConditionComponent : Component
{
    /// <summary>
    /// How much more likely a member of a department is to be picked. The highest weight counts, everyone else has 1.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<DepartmentPrototype>, float> DepartmentWeights = new();

    /// <summary>
    /// The body the target had when they were last seen in it. Their mind may be a ghost by now.
    /// </summary>
    [ViewVariables]
    public EntityUid? Body;

    /// <summary>
    /// How much of the interrogation is done, from 0 to 1.
    /// </summary>
    [ViewVariables]
    public float Progress;
}

/// <summary>
/// Drains the power grid until it collects the energy its objective asks for. Unlike the common power sink it never explodes.
/// </summary>
[RegisterComponent, Access(typeof(InfiltratorPowerSinkSystem))]
public sealed partial class InfiltratorPowerSinkComponent : Component
{
    /// <summary>
    /// How much power the sink draws, in watts.
    /// </summary>
    [DataField]
    public float DrawRate = 10_000_000f;

    /// <summary>
    /// The sink has done its job and switched off.
    /// </summary>
    [ViewVariables]
    public bool Finished;

    [DataField]
    public SoundSpecifier FinishSound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");
}

/// <summary>
/// Added to the equipment delivered for an objective, so that its work counts only for the team that got it.
/// </summary>
[RegisterComponent, Access(typeof(InfiltratorObjectiveSystem))]
public sealed partial class InfiltratorEquipmentComponent : Component
{
    [ViewVariables]
    public EntityUid Rule;
}

/// <summary>
/// The place in the infiltrator base where the equipment for the objectives is delivered.
/// </summary>
[RegisterComponent]
public sealed partial class InfiltratorDeliveryPointComponent : Component;
