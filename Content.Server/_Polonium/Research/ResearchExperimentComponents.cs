using Content.Shared._Polonium.Research;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Research;

/// <summary>
/// Experiments of a research server.
/// </summary>
[RegisterComponent, Access(typeof(ResearchExperimentSystem))]
public sealed partial class ResearchExperimentsComponent : Component
{
    /// <summary>
    /// The part of a technology's cost that a finished experiment saves or pays back.
    /// </summary>
    [DataField]
    public float Discount = 0.3f;

    /// <summary>
    /// Experiments that can be worked on, at most one per discipline.
    /// </summary>
    [ViewVariables]
    public List<ActiveResearchExperiment> Active = new();

    /// <summary>
    /// The newest experiment of each discipline, so the same one does not come twice in a row.
    /// </summary>
    [ViewVariables]
    public Dictionary<ProtoId<TechDisciplinePrototype>, ProtoId<ResearchExperimentPrototype>> Last = new();

    /// <summary>
    /// Technologies that had an experiment. Each gets only one, so discounts do not add up.
    /// </summary>
    [ViewVariables]
    public HashSet<ProtoId<TechnologyPrototype>> Targeted = new();

    [ViewVariables]
    public HashSet<ProtoId<TechnologyPrototype>> Discounted = new();

    /// <summary>
    /// Objects that already counted. Otherwise the same few guns would finish every experiment.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Scanned = new();
}

public sealed class ActiveResearchExperiment(ResearchExperimentPrototype experiment, ProtoId<TechnologyPrototype> technology)
{
    public readonly ResearchExperimentPrototype Experiment = experiment;
    public ProtoId<TechnologyPrototype> Technology = technology;

    /// <summary>
    /// Entity prototypes or species scanned so far, with the object that counted.
    /// </summary>
    public readonly Dictionary<string, EntityUid> Kinds = new();
}

/// <summary>
/// A hand-held device that scans objects for experiments.
/// </summary>
[RegisterComponent]
public sealed partial class ResearchExperimentScannerComponent : Component;

/// <summary>
/// A console that lists experiments.
/// </summary>
[RegisterComponent]
public sealed partial class ResearchExperimentConsoleComponent : Component;
