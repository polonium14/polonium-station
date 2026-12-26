using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Research;

/// <summary>
/// What R&amp;D consoles show of the research tree. Values of <see cref="CCVar.CCVars.ResearchTreeMode"/>.
/// </summary>
public enum ResearchTreeMode
{
    /// <summary>
    /// There is no tree. Consoles offer random technology cards instead.
    /// </summary>
    Disabled = 0,

    Visible = 1,

    /// <summary>
    /// Technologies are hidden until something leading to them was researched.
    /// </summary>
    Hidden = 2,

    /// <summary>
    /// Like <see cref="Hidden"/>, but the tiers that a main discipline locks in the others are always shown.
    /// </summary>
    HiddenExceptTopTier = 3,
}

/// <summary>
/// Whether a technology in the research tree can be bought, and if not, what is in the way.
/// </summary>
[Serializable, NetSerializable]
public enum ResearchTreeStatus : byte
{
    Researched,
    /// <summary>
    /// Points may still be missing. Clients work that out for display, because they know the points and the cost.
    /// </summary>
    Available,

    /// <summary>
    /// Never sent by the server, see <see cref="Available"/>.
    /// </summary>
    TooExpensive,
    MissingPrerequisites,
    TierClosed,

    /// <summary>
    /// Another discipline was made the main one, which locks the highest tiers of this one.
    /// </summary>
    DisciplineLocked,

    /// <summary>
    /// The console does not reveal this technology yet.
    /// </summary>
    Unknown,
}

/// <summary>
/// One technology as an R&amp;D console sees it.
/// </summary>
/// <param name="Technology">Null if the console does not reveal the technology yet.</param>
/// <param name="Prerequisites">Indices of the required nodes in <see cref="ResearchTreeBoundInterfaceState.Nodes"/>.</param>
/// <param name="Cost">Includes experiment discounts. Null if the console does not reveal the technology yet.</param>
[Serializable, NetSerializable]
public sealed record ResearchTreeNode(
    ProtoId<TechnologyPrototype>? Technology,
    ProtoId<TechDisciplinePrototype> Discipline,
    int Tier,
    Vector2i Position,
    ResearchTreeStatus Status,
    int[] Prerequisites,
    int? Cost);

/// <summary>
/// How far a discipline is from opening its next tier.
/// </summary>
/// <param name="Needed">Technologies of the open tier needed for the next one. Null if no further tier can be opened.</param>
[Serializable, NetSerializable]
public sealed record ResearchTierProgress(
    ProtoId<TechDisciplinePrototype> Discipline,
    int Tier,
    int Researched,
    int? Needed);

[Serializable, NetSerializable]
public sealed class ResearchTreeBoundInterfaceState(
    int points,
    ProtoId<TechDisciplinePrototype>? mainDiscipline,
    ResearchTreeNode[] nodes,
    ResearchTierProgress[] tiers) : BoundUserInterfaceState
{
    public readonly int Points = points;
    public readonly ProtoId<TechDisciplinePrototype>? MainDiscipline = mainDiscipline;

    /// <summary>
    /// The whole tree. Empty if the console has no research server.
    /// </summary>
    public readonly ResearchTreeNode[] Nodes = nodes;

    public readonly ResearchTierProgress[] Tiers = tiers;
}

/// <summary>
/// New points of the research server, when nothing else about the tree changed.
/// </summary>
[Serializable, NetSerializable]
public sealed class ResearchTreePointsMessage(int points) : BoundUserInterfaceMessage
{
    public readonly int Points = points;
}
