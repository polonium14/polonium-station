using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Research;

[Serializable, NetSerializable]
public enum ResearchExperimentConsoleUiKey : byte
{
    Key,
}

/// <param name="Reward">Points taken off the price of the technology, or paid back if it was already researched.</param>
/// <param name="Refund">Whether the technology was already researched.</param>
[Serializable, NetSerializable]
public sealed record ResearchExperimentEntry(
    ProtoId<ResearchExperimentPrototype> Experiment,
    int Progress,
    ProtoId<TechnologyPrototype> Technology,
    int Reward,
    bool Refund);

[Serializable, NetSerializable]
public sealed class ResearchExperimentBoundInterfaceState(bool hasServer, ResearchExperimentEntry[] experiments) : BoundUserInterfaceState
{
    public readonly bool HasServer = hasServer;
    public readonly ResearchExperimentEntry[] Experiments = experiments;
}
