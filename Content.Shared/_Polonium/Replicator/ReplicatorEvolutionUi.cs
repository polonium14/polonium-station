using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Replicator;

[Serializable, NetSerializable]
public enum ReplicatorEvolutionUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class ReplicatorEvolutionState(int budget, int nestLevel) : BoundUserInterfaceState
{
    public readonly int Budget = budget;

    /// <summary>
    /// Zero when the replicator has no nest.
    /// </summary>
    public readonly int NestLevel = nestLevel;
}

[Serializable, NetSerializable]
public sealed class ReplicatorEvolutionGrowMessage(ProtoId<ReplicatorModulePrototype> module) : BoundUserInterfaceMessage
{
    public readonly ProtoId<ReplicatorModulePrototype> Module = module;
}

[Serializable, NetSerializable]
public sealed class ReplicatorEvolutionSpecializeMessage(ProtoId<ReplicatorClassPrototype> @class) : BoundUserInterfaceMessage
{
    public readonly ProtoId<ReplicatorClassPrototype> Class = @class;
}

[Serializable, NetSerializable]
public sealed partial class ReplicatorModuleInstallDoAfterEvent : DoAfterEvent
{
    [DataField]
    public ProtoId<ReplicatorModulePrototype> Module;

    private ReplicatorModuleInstallDoAfterEvent()
    {
    }

    public ReplicatorModuleInstallDoAfterEvent(ProtoId<ReplicatorModulePrototype> module)
    {
        Module = module;
    }

    public override DoAfterEvent Clone() => this;
}

[Serializable, NetSerializable]
public sealed partial class ReplicatorSpecializeDoAfterEvent : DoAfterEvent
{
    [DataField]
    public ProtoId<ReplicatorClassPrototype> Class;

    private ReplicatorSpecializeDoAfterEvent()
    {
    }

    public ReplicatorSpecializeDoAfterEvent(ProtoId<ReplicatorClassPrototype> @class)
    {
        Class = @class;
    }

    public override DoAfterEvent Clone() => this;
}
