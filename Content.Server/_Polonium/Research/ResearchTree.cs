using System.Linq;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Research;

/// <summary>
/// The links and layout of all technologies for one round.
/// </summary>
public sealed class ResearchTree
{
    /// <summary>
    /// Every technology of the tree. The order is random, so an index does not give away which technology it is.
    /// </summary>
    public readonly IReadOnlyList<ResearchTreeEntry> Entries;

    /// <summary>
    /// For every entry, the indices of its prerequisites.
    /// </summary>
    public readonly int[][] PrerequisiteIndices;

    private readonly Dictionary<ProtoId<TechnologyPrototype>, int> _indices = new();

    public ResearchTree(IReadOnlyList<ResearchTreeEntry> entries)
    {
        Entries = entries;
        for (var i = 0; i < entries.Count; i++)
        {
            _indices.Add(entries[i].Technology, i);
        }

        PrerequisiteIndices = entries.Select(e => e.Prerequisites.Select(p => _indices[p]).ToArray()).ToArray();
    }

    public bool TryGetEntry(ProtoId<TechnologyPrototype> technology, out ResearchTreeEntry entry)
    {
        entry = default;
        if (!_indices.TryGetValue(technology, out var index))
            return false;

        entry = Entries[index];
        return true;
    }
}

/// <param name="Prerequisites">All of these must be researched first.</param>
/// <param name="Position">Unique grid cell. Y grows downwards.</param>
public readonly record struct ResearchTreeEntry(
    ProtoId<TechnologyPrototype> Technology,
    IReadOnlyList<ProtoId<TechnologyPrototype>> Prerequisites,
    Vector2i Position);
